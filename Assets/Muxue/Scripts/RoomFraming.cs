using UnityEngine;

namespace PetGirlClub
{
    [RequireComponent(typeof(Camera))]
    public sealed class RoomFraming : MonoBehaviour
    {
        public Vector2 roomSize = new Vector2(16,9);
        Camera view;
        void Awake() { view = GetComponent<Camera>(); Application.targetFrameRate=30; }
        void LateUpdate() { view.orthographicSize = .5f*Mathf.Max(roomSize.y, roomSize.x/view.aspect); }
    }
}
