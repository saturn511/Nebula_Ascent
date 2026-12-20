using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceAdventure
{
    /// <summary>
    /// Press F3 in Play Mode to show FPS, per-frame GC allocation and used memory.
    /// Used as before/after evidence for the performance optimization.
    /// </summary>
    public class PerfOverlay : MonoBehaviour
    {
        public bool visible = false;

        private ProfilerRecorder gcRecorder;
        private float smoothedDelta = 0.016f;

        void OnEnable()
        {
            gcRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        }

        void OnDisable()
        {
            gcRecorder.Dispose();
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
                visible = !visible;
            smoothedDelta = Mathf.Lerp(smoothedDelta, Time.unscaledDeltaTime, 0.05f);
        }

        void OnGUI()
        {
            if (!visible) return;
            float fps = smoothedDelta > 0f ? 1f / smoothedDelta : 0f;
            long gc = gcRecorder.Valid ? gcRecorder.LastValue : 0;
            long mem = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();

            GUI.color = Color.white;
            GUI.Box(new Rect(10, 10, 360, 96), "");
            GUI.Label(new Rect(20, 16, 340, 22), "PERF (F3)   FPS: " + fps.ToString("0"));
            GUI.Label(new Rect(20, 38, 340, 22), "GC alloc / frame: " + gc + " bytes");
            GUI.Label(new Rect(20, 60, 340, 22), "Total allocated memory: " + (mem / (1024f * 1024f)).ToString("0.0") + " MB");
        }
    }
}
