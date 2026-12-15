#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Claw
{
    public sealed class DevelopmentFrameDisplay : MonoBehaviour
    {
        const double WindowSeconds = 1d;
        const double RefreshSeconds = 0.2d;
        const double SlowFrameMs = 16.7d;
        const double LongFrameMs = 33d;

        readonly Queue<(double time, double milliseconds)> _frames = new(256);
        bool _visible;
        double _previousFrameTime, _nextRefresh;
        string _text = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var display = new GameObject("Development frame display");
            display.AddComponent<DevelopmentFrameDisplay>();
            DontDestroyOnLoad(display);
        }

        void Update()
        {
            if (Keyboard.current?.f3Key.wasPressedThisFrame == true)
            {
                _visible = !_visible;
                _frames.Clear();
                _text = "";
                _previousFrameTime = Time.realtimeSinceStartupAsDouble;
                _nextRefresh = _previousFrameTime;
                return;
            }
            if (!_visible) return;

            double now = Time.realtimeSinceStartupAsDouble;
            _frames.Enqueue((now, (now - _previousFrameTime) * 1000d));
            _previousFrameTime = now;
            while (_frames.Count != 0 && now - _frames.Peek().time > WindowSeconds)
                _frames.Dequeue();

            if (now < _nextRefresh) return;
            _nextRefresh = now + RefreshSeconds;
            double total = 0d, maximum = 0d;
            int slow = 0, longFrames = 0;
            foreach (var frame in _frames)
            {
                double milliseconds = frame.milliseconds;
                total += milliseconds;
                if (milliseconds > maximum) maximum = milliseconds;
                if (milliseconds > SlowFrameMs) slow++;
                if (milliseconds > LongFrameMs) longFrames++;
            }

            _text = $"1 s  avg {total / _frames.Count:F1} ms   max {maximum:F1} ms\n" +
                    $">16.7 ms: {slow}     >33 ms: {longFrames}     [F3]";
        }

        void OnGUI()
        {
            if (!_visible || _text.Length == 0) return;
            GUI.Box(new Rect(10, Screen.height - 64, 272, 54), GUIContent.none);
            GUI.Label(new Rect(20, Screen.height - 60, 254, 48), _text);
        }
    }
}
#endif
