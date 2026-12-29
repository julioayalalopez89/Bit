using System;
using System.Collections;
using System.Runtime.InteropServices;
using Bit.Soul;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Bit.World
{
    // A test, only for the built Windows game: the character lives on the desktop, over all the other programs and without
    // a background. What it does there is in CareDesktop.cs.
    // Windows can only show a see-through game with some start options (Direct3D 11, old way of showing pictures), so the
    // game closes and opens again to go to the desktop and to come back. The soul is saved before.
    // The window fills the desktop, without the taskbar. Clicks go through it to the other programs, except when the mouse is over the character.
    // The world is flat here (see WallSphere) and the wall and the flashlight do not exist.
    public class DesktopWindow : MonoBehaviour
    {
        const string DesktopOption = "-bit-desktop", MapOption = "-bit-map", BackOption = "-bit-back";
        const float WorldHeight = 16f; // units from the bottom to the top of the monitor
        const int FramesPerSecond = 30; // it is open all day, so it uses little of the computer

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        public static readonly bool CanOpen = true;
        public static readonly bool On = Array.IndexOf(Environment.GetCommandLineArgs(), DesktopOption) >= 0;
#else
        public static readonly bool CanOpen = false;
        public static readonly bool On = false;
#endif
        // The player pressed Map on the desktop.
        public static bool StartsAtMap => CanOpen && Array.IndexOf(Environment.GetCommandLineArgs(), MapOption) >= 0;

        // True while the mouse is over something that can be pressed.
        public static bool TakesClicks { get; set; }

        static bool leaving;

        public static void Open() => Restart(DesktopOption + " -force-d3d11 -force-d3d11-bitblt-model -popupwindow -screen-fullscreen 0 "
            + BackOption + " " + Screen.width + " " + Screen.height + " " + (Screen.fullScreen ? 1 : 0));

        // Back to the whole world, in a window like the one before.
        public static void GoBack(bool toMap)
        {
            string[] all = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(all, BackOption);
            string size = i >= 0 && i + 3 < all.Length && int.TryParse(all[i + 1], out int w) && int.TryParse(all[i + 2], out int h)
                ? "-screen-width " + w + " -screen-height " + h + " -screen-fullscreen " + (all[i + 3] == "0" ? 0 : 1) : "";
            Restart(size + (toMap ? " " + MapOption : ""));
        }

        static void Restart(string options)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (leaving) return;
            if (SoulKeeper.Instance != null) SoulKeeper.Instance.Save();
            try
            {
                using (var me = System.Diagnostics.Process.GetCurrentProcess())
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(me.MainModule.FileName, options) { UseShellExecute = false });
            }
            catch (Exception e) { Debug.LogError("[Desktop] The game could not open again: " + e.Message); return; }
            leaving = true;
            Application.Quit();
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [StructLayout(LayoutKind.Sequential)] struct Point { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct Area { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int Size; public Area Monitor, Work; public uint Flags; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string kind, string title);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLong(IntPtr window, int what);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLong(IntPtr window, int what, IntPtr value);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr window, uint key, byte alpha, uint flags);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
        [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr window, ref Point p);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int what);
        [StructLayout(LayoutKind.Sequential)] struct Behind { public uint Flags; public int Enable; public IntPtr Region; public int OnMaximized; }
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr it);
        [DllImport("dwmapi.dll")] static extern int DwmEnableBlurBehindWindow(IntPtr window, ref Behind behind);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);

        const int Style = -16, ExtraStyle = -20;
        const long Popup = 0x80000000L, Visible = 0x10000000L;
        const long Layered = 0x80000, ClicksThrough = 0x20;
        static readonly IntPtr AlwaysOnTop = new IntPtr(-1);

        static IntPtr window;
        bool through;

        static IntPtr FindWindow()
        {
            for (IntPtr w = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "UnityWndClass", null); w != IntPtr.Zero; w = FindWindowEx(IntPtr.Zero, w, "UnityWndClass", null))
            {
                GetWindowThreadProcessId(w, out uint process);
                if (process == GetCurrentProcessId()) return w;
            }
            return IntPtr.Zero;
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = FramesPerSecond;
            Shader.SetGlobalFloat("_BitDesktop", 1f);

            var cam = Camera.main;
            var parallax = cam.GetComponent<DepthParallax>();
            if (parallax != null) parallax.enabled = false;
            cam.transform.SetPositionAndRotation(new Vector3(0f, 0f, -10f), Quaternion.identity);
            cam.orthographic = true;
            cam.orthographicSize = WorldHeight * 0.5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.clear;
            cam.allowHDR = false; // its pictures have no place for transparency
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;

            while ((window = FindWindow()) == IntPtr.Zero) yield return null;
            yield return null;

            var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            GetMonitorInfo(MonitorFromWindow(window, 2), ref info);
            Area work = info.Work;
            // As big as the whole monitor, Windows would treat it like a full-screen game.
            if (work.Bottom - work.Top >= info.Monitor.Bottom - info.Monitor.Top) work.Bottom--;
            unitPixels = (info.Monitor.Bottom - info.Monitor.Top) / WorldHeight;

            SetWindowLong(window, Style, new IntPtr(Popup | Visible));
            SetClicksThrough(true);
            SetLayeredWindowAttributes(window, 0, 255, 2);
            int square = 1;
            DwmSetWindowAttribute(window, 33, ref square, 4); // no round corners
            // "Blur" of an empty part: Windows then uses the transparency of the picture and blurs nothing.
            IntPtr nothing = CreateRectRgn(0, 0, -1, -1);
            var behind = new Behind { Flags = 1 | 2, Enable = 1, Region = nothing };
            DwmEnableBlurBehindWindow(window, ref behind);
            DeleteObject(nothing);
            SetWindowPos(window, AlwaysOnTop, work.Left, work.Top, work.Right - work.Left, work.Bottom - work.Top, 0x20 | 0x40 | 0x10); // new style, show, do not take the keyboard
        }

        float unitPixels;

        void SetClicksThrough(bool on)
        {
            through = on;
            long extra = GetWindowLong(window, ExtraStyle).ToInt64() | Layered;
            SetWindowLong(window, ExtraStyle, new IntPtr(on ? extra | ClicksThrough : extra & ~ClicksThrough));
        }

        void LateUpdate()
        {
            if (window == IntPtr.Zero || unitPixels <= 0f) return;
            Camera.main.orthographicSize = Screen.height * 0.5f / unitPixels;
            if (through == TakesClicks) SetClicksThrough(!TakesClicks);
        }

        // The mouse, also while another program is used. Pixels, y down, like the buttons.
        public static void Mouse(out Vector2 p, out bool down)
        {
            GetCursorPos(out Point at);
            ScreenToClient(window, ref at);
            p = new Vector2(at.X, at.Y);
            down = (GetAsyncKeyState(GetSystemMetrics(23) != 0 ? 2 : 1) & 0x8000) != 0; // the buttons can be swapped
        }

        // False if another window covers this one where the mouse is.
        public static bool MouseIsOnTop()
        {
            GetCursorPos(out Point at);
            return WindowFromPoint(at) == window;
        }
#else
        public static void Mouse(out Vector2 p, out bool down) { p = Vector2.zero; down = false; }
        public static bool MouseIsOnTop() => false;
#endif
    }
}
