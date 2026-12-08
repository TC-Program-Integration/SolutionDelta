using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SolutionDelta.UI.Guided
{
    /// <summary>The grey hint text inside an empty text box</summary>
    internal static class Cue
    {
        private const int EmSetCueBanner = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        /// <summary>Sets the hint; it appears once the handle exists</summary>
        public static void Set(TextBox box, string hint)
        {
            void Apply() => SendMessage(box.Handle, EmSetCueBanner, (IntPtr)1, hint);
            if (box.IsHandleCreated)
            {
                Apply();
            }
            else
            {
                box.HandleCreated += (s, e) => Apply();
            }
        }
    }
}
