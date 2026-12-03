using System;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using UnityEngine;

namespace PetGirlClub
{
    [DisallowMultipleComponent]
    public sealed class LocalWallClock : MonoBehaviour
    {
        [SerializeField, Tooltip("Hour hand with twelve o'clock along local +Y.")]
        Transform hourHand;

        [SerializeField, Tooltip("Minute hand with twelve o'clock along local +Y.")]
        Transform minuteHand;

        int displayedMinute = -1;
        double nextRefresh;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern int MuxueLocalMinutes();
#endif

        void OnEnable()
        {
            displayedMinute = -1;
            Refresh();
        }

        void Update()
        {
            if (Time.realtimeSinceStartupAsDouble >= nextRefresh)
                Refresh();
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused && isActiveAndEnabled)
                Refresh();
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused && isActiveAndEnabled)
                Refresh();
        }

        void Refresh()
        {
            nextRefresh = Time.realtimeSinceStartupAsDouble + 1;
            int localMinutes = ReadLocalMinutes();
            if (localMinutes == displayedMinute) return;

            displayedMinute = localMinutes;
            if (hourHand)
                hourHand.localRotation = Quaternion.Euler(0, 0, -(localMinutes % 720) * 0.5f);
            if (minuteHand)
                minuteHand.localRotation = Quaternion.Euler(0, 0, -(localMinutes % 60) * 6f);
        }

        static int ReadLocalMinutes()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return MuxueLocalMinutes();
#else
            DateTime now = DateTime.Now;
            return now.Hour * 60 + now.Minute;
#endif
        }
    }
}
