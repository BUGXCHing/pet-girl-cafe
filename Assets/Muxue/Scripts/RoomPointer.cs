using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PetGirlClub
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class RoomPointer : MonoBehaviour
    {
        [SerializeField, Range(0, 1)] float minimumAlpha = .12f;
        [SerializeField, Min(0)] float movementTolerance = .025f;

        const int Mouse = -1;
        const double GirlHoldSeconds = 5;
        readonly Dictionary<int, Press> presses = new Dictionary<int, Press>();
        readonly HashSet<int> activePointers = new HashSet<int>();
        readonly Dictionary<Sprite, SpriteGeometry> geometry = new Dictionary<Sprite, SpriteGeometry>();
        Camera view;
        GirlPress girlPress;

        void Awake() => view = GetComponent<Camera>();

        void OnDisable() => CancelInput();

        void OnApplicationFocus(bool focused)
        {
            if (!focused) CancelInput();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) CancelInput();
        }

        void CancelInput()
        {
            presses.Clear();
            activePointers.Clear();
            girlPress = null;
        }

        public void RestoreListeningMix(string code)
        {
            if (string.IsNullOrEmpty(code) || code.Length != 6) return;
            string[] ids = { "window", "lamp", "bowls", "hearth", "board", "clock" };
            foreach (char level in code)
                if (level < '0' || level > '2') return;
            foreach (var sound in FindObjectsByType<AmbientSound>())
            {
                int index = Array.IndexOf(ids, sound.InteractionId);
                if (index < 0) continue;
                int target = code[index] - '0';
                while (sound.isActiveAndEnabled && sound.Level != target) sound.Cycle();
            }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        bool browserHandlesInput;

        public void EnableBrowserInput()
        {
            if (browserHandlesInput) return;
            browserHandlesInput = true;
            CancelInput();
        }

        // Called directly inside the browser gesture so iOS can authorise audio
        // after Unity's usual alpha, occlusion and drag checks have passed.
        public void BrowserPointer(string message)
        {
            if (!browserHandlesInput) return;
            if (message == "reset")
            {
                CancelInput();
                return;
            }
            if (message == "interrupt")
            {
                girlPress = null;
                return;
            }
            var parts = message.Split(',');
            if (parts.Length != 4 || !int.TryParse(parts[1], out int id)) return;
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            var style = System.Globalization.NumberStyles.Float;
            if (!float.TryParse(parts[2], style, culture, out float x) ||
                !float.TryParse(parts[3], style, culture, out float y)) return;
            var position = new Vector2(x * Screen.width, y * Screen.height);
            switch (parts[0])
            {
                case "begin":
                    Begin(id, position);
                    break;
                case "move": CancelDrag(id, position); break;
                case "end": End(id, position); break;
                case "cancel": Cancel(id); break;
            }
        }
#endif

        void Update()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (browserHandlesInput)
            {
                AdvanceGirlPress();
                return;
            }
#endif
            if (Input.touchCount > 0)
            {
                Cancel(Mouse);
                if (Input.touchCount > 1) girlPress = null;
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    switch (touch.phase)
                    {
                        case TouchPhase.Began:
                            Begin(touch.fingerId, touch.position);
                            break;
                        case TouchPhase.Ended:
                            End(touch.fingerId, touch.position);
                            break;
                        case TouchPhase.Moved:
                            CancelDrag(touch.fingerId, touch.position);
                            break;
                        case TouchPhase.Canceled:
                            Cancel(touch.fingerId);
                            break;
                    }
                }
                if (Input.touchCount > 1) girlPress = null;
                AdvanceGirlPress();
                return;
            }

            Vector2 mouse = Input.mousePosition;
            if (Input.GetMouseButtonDown(0)) Begin(Mouse, mouse);
            if (Input.GetMouseButton(0)) CancelDrag(Mouse, mouse);
            if (Input.GetMouseButtonUp(0)) End(Mouse, mouse);
            AdvanceGirlPress();
        }

        void Begin(int pointerId, Vector2 position)
        {
            if (!activePointers.Add(pointerId))
            {
                Cancel(pointerId);
                return;
            }
            if (activePointers.Count > 1) girlPress = null;
            AmbientSound target = Pick(position);
            if (!target) return;
            if (target.InteractionId != "girl")
            {
                presses[pointerId] = new Press(target, position);
                return;
            }
            if (activePointers.Count != 1) return;

            AmbientSound board = null;
            AmbientSound bowls = null;
            if (target.Level == 0)
            {
                foreach (AmbientSound sound in FindObjectsByType<AmbientSound>())
                {
                    if (!IsPlaying(sound)) continue;
                    if (sound.InteractionId == "board") board = sound;
                    if (sound.InteractionId == "bowls") bowls = sound;
                }
                if (!board || !bowls) return;
            }
            girlPress = new GirlPress(pointerId, target, position, board, bowls);
        }

        void CancelDrag(int pointerId, Vector2 position)
        {
            if (girlPress != null && girlPress.PointerId == pointerId)
            {
                girlPress.Position = position;
                if (!IsValidGirlPress(girlPress)) girlPress = null;
            }
            if (presses.TryGetValue(pointerId, out Press press) && MovedTooFar(press, position))
                presses.Remove(pointerId);
        }

        void Cancel(int pointerId)
        {
            if (girlPress != null && girlPress.PointerId == pointerId) girlPress = null;
            activePointers.Remove(pointerId);
            presses.Remove(pointerId);
        }

        void End(int pointerId, Vector2 position)
        {
            CancelDrag(pointerId, position);
            if (girlPress != null && girlPress.PointerId == pointerId) AdvanceGirlPress();
            activePointers.Remove(pointerId);
            if (girlPress != null && girlPress.PointerId == pointerId) girlPress = null;
            if (!presses.TryGetValue(pointerId, out Press press)) return;
            presses.Remove(pointerId);
            if (press.Target && !MovedTooFar(press, position) && Pick(position) == press.Target)
                press.Target.Cycle(position);
        }

        void AdvanceGirlPress()
        {
            GirlPress press = girlPress;
            if (press == null) return;
            if (!IsValidGirlPress(press))
            {
                girlPress = null;
                return;
            }
            if (Time.realtimeSinceStartupAsDouble - press.StartedAt < GirlHoldSeconds) return;
            girlPress = null;
            press.Initial.Target.Cycle(press.Position);
        }

        bool IsValidGirlPress(GirlPress press) =>
            press.Initial.Target && press.Initial.Target.Level == press.InitialLevel &&
            (press.InitialLevel != 0 ||
                (IsPlaying(press.Board) && IsPlaying(press.Bowls) &&
                 press.Board.OffRevision == press.BoardOffRevision &&
                 press.Bowls.OffRevision == press.BowlsOffRevision)) &&
            !MovedTooFar(press.Initial, press.Position) && Pick(press.Position) == press.Initial.Target;

        static bool IsPlaying(AmbientSound sound) => sound && sound.isActiveAndEnabled && sound.Level > 0;

        bool MovedTooFar(Press press, Vector2 position)
        {
            float limit = Mathf.Min(view.pixelWidth, view.pixelHeight) * movementTolerance;
            return (position - press.Position).sqrMagnitude > limit * limit;
        }

        public AmbientSound Pick(Vector2 screenPosition)
        {
            if (!view) view = GetComponent<Camera>();
            if (!view.pixelRect.Contains(screenPosition)) return null;

            Ray ray = view.ScreenPointToRay(screenPosition);
            SpriteRenderer front = null;
            foreach (SpriteRenderer renderer in FindObjectsByType<SpriteRenderer>())
            {
                if (!renderer.enabled || renderer.forceRenderingOff || !renderer.sprite ||
                    (view.cullingMask & (1 << renderer.gameObject.layer)) == 0 ||
                    (renderer.TryGetComponent<RoomPointerIgnore>(out var ignored) && ignored.enabled))
                    continue;
                if (!HitVisiblePixel(renderer, ray)) continue;
                if (!front || CompareFront(renderer, front) > 0) front = renderer;
            }

            if (!front) return null;
            AmbientSound target = front.GetComponentInParent<AmbientSound>();
            return target && target.isActiveAndEnabled ? target : null;
        }

        bool HitVisiblePixel(SpriteRenderer renderer, Ray ray)
        {
            if (renderer.color.a <= minimumAlpha || !renderer.bounds.IntersectRay(ray)) return false;

            Transform spriteTransform = renderer.transform;
            Vector3 direction = spriteTransform.InverseTransformVector(ray.direction);
            if (Mathf.Abs(direction.z) < .00001f) return false;
            Vector3 origin = spriteTransform.InverseTransformPoint(ray.origin);
            float distance = -origin.z / direction.z;
            if (distance < 0 || view.WorldToViewportPoint(ray.GetPoint(distance)).z > view.farClipPlane) return false;
            Vector2 point = origin + direction * distance;
            if (renderer.flipX) point.x = -point.x;
            if (renderer.flipY) point.y = -point.y;

            Sprite sprite = renderer.sprite;
            if (!geometry.TryGetValue(sprite, out SpriteGeometry mesh))
            {
                mesh = new SpriteGeometry(sprite);
                geometry.Add(sprite, mesh);
            }
            if (!mesh.TryGetUV(point, out Vector2 uv)) return false;

            // An unconfigured foreground sprite still occludes its mesh. Room sprites retain their alpha.
            Texture2D texture = sprite.texture;
            if (!texture.isReadable) return true;
            return texture.GetPixelBilinear(uv.x, uv.y).a * renderer.color.a > minimumAlpha;
        }

        int CompareFront(SpriteRenderer a, SpriteRenderer b)
        {
            var aGroups = a.GetComponentsInParent<SortingGroup>();
            var bGroups = b.GetComponentsInParent<SortingGroup>();
            int aIndex = OutermostGroup(aGroups);
            int bIndex = OutermostGroup(bGroups);

            while (aIndex >= 0 && bIndex >= 0 && aGroups[aIndex] == bGroups[bIndex])
            {
                do { aIndex--; } while (aIndex >= 0 && !aGroups[aIndex].enabled);
                do { bIndex--; } while (bIndex >= 0 && !bGroups[bIndex].enabled);
            }

            SortingGroup aGroup = aIndex >= 0 ? aGroups[aIndex] : null;
            SortingGroup bGroup = bIndex >= 0 ? bGroups[bIndex] : null;
            int aLayer = aGroup ? aGroup.sortingLayerID : a.sortingLayerID;
            int bLayer = bGroup ? bGroup.sortingLayerID : b.sortingLayerID;
            int layer = SortingLayer.GetLayerValueFromID(aLayer).CompareTo(SortingLayer.GetLayerValueFromID(bLayer));
            if (layer != 0) return layer;

            int order = (aGroup ? aGroup.sortingOrder : a.sortingOrder)
                .CompareTo(bGroup ? bGroup.sortingOrder : b.sortingOrder);
            if (order != 0) return order;

            int queue = (a.sharedMaterial ? a.sharedMaterial.renderQueue : 0)
                .CompareTo(b.sharedMaterial ? b.sharedMaterial.renderQueue : 0);
            if (queue != 0) return queue;

            Vector3 aPoint = aGroup ? aGroup.transform.position : SortPoint(a);
            Vector3 bPoint = bGroup ? bGroup.transform.position : SortPoint(b);
            int distance = SortDistance(bPoint).CompareTo(SortDistance(aPoint));
            return distance != 0 ? distance : a.GetEntityId().GetHashCode().CompareTo(b.GetEntityId().GetHashCode());
        }

        static int OutermostGroup(SortingGroup[] groups)
        {
            for (int i = 0; i < groups.Length; i++)
                if (groups[i].enabled && groups[i].sortAtRoot) return i;
            for (int i = groups.Length - 1; i >= 0; i--)
                if (groups[i].enabled) return i;
            return -1;
        }

        static Vector3 SortPoint(SpriteRenderer renderer) =>
            renderer.spriteSortPoint == SpriteSortPoint.Pivot ? renderer.transform.position : renderer.bounds.center;

        float SortDistance(Vector3 point)
        {
            Vector3 offset = point - view.transform.position;
            TransparencySortMode mode = view.transparencySortMode;
            if (mode == TransparencySortMode.CustomAxis) return Vector3.Dot(offset, view.transparencySortAxis);
            if (mode == TransparencySortMode.Default)
            {
                mode = GraphicsSettings.transparencySortMode;
                if (mode == TransparencySortMode.CustomAxis)
                    return Vector3.Dot(offset, GraphicsSettings.transparencySortAxis);
            }
            if (mode == TransparencySortMode.Orthographic || (mode == TransparencySortMode.Default && view.orthographic))
                return Vector3.Dot(offset, view.transform.forward);
            return offset.sqrMagnitude;
        }

        readonly struct Press
        {
            public readonly AmbientSound Target;
            public readonly Vector2 Position;

            public Press(AmbientSound target, Vector2 position)
            {
                Target = target;
                Position = position;
            }
        }

        sealed class GirlPress
        {
            public readonly int PointerId;
            public readonly Press Initial;
            public readonly int InitialLevel;
            public readonly AmbientSound Board;
            public readonly AmbientSound Bowls;
            public readonly uint BoardOffRevision;
            public readonly uint BowlsOffRevision;
            public readonly double StartedAt;
            public Vector2 Position;

            public GirlPress(int pointerId, AmbientSound target, Vector2 position, AmbientSound board, AmbientSound bowls)
            {
                PointerId = pointerId;
                Initial = new Press(target, position);
                InitialLevel = target.Level;
                Board = board;
                Bowls = bowls;
                BoardOffRevision = board ? board.OffRevision : 0;
                BowlsOffRevision = bowls ? bowls.OffRevision : 0;
                StartedAt = Time.realtimeSinceStartupAsDouble;
                Position = position;
            }
        }

        sealed class SpriteGeometry
        {
            readonly Vector2[] vertices;
            readonly Vector2[] uvs;
            readonly ushort[] triangles;

            public SpriteGeometry(Sprite sprite)
            {
                vertices = sprite.vertices;
                uvs = sprite.uv;
                triangles = sprite.triangles;
            }

            public bool TryGetUV(Vector2 point, out Vector2 uv)
            {
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    Vector2 ab = vertices[b] - vertices[a];
                    Vector2 ac = vertices[c] - vertices[a];
                    Vector2 ap = point - vertices[a];
                    float area = Cross(ab, ac);
                    if (Mathf.Abs(area) < .00001f) continue;
                    float weightB = Cross(ap, ac) / area;
                    float weightC = Cross(ab, ap) / area;
                    float weightA = 1 - weightB - weightC;
                    if (weightA < 0 || weightB < 0 || weightC < 0) continue;

                    uv = weightA * uvs[a] + weightB * uvs[b] + weightC * uvs[c];
                    return true;
                }
                uv = default;
                return false;
            }

            static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        }
    }
}
