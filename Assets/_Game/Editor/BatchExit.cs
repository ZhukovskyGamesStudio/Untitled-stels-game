using UnityEditor;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The end of every batch run (-executeMethod): the work saved and said, the process ends at once — never through
    /// Unity's own teardown, which now and then never ends. 6000.6.0f1 (caught twice under cdb on 2026-12-02, about every
    /// other player build): <c>EditorApplication.Exit</c> → <c>ExitProcess</c> → the allocator's exit hook
    /// (<c>_mi_auto_process_done</c> → <c>mi_theap_collect</c> → <c>_mi_page_free_collect</c>) walks a free list that has
    /// gone round in a circle, on one thread, forever. The process is already exiting, so Windows refuses to terminate it
    /// ("no running instance"); each one so stuck spins three quarters of a core until that thread is ended (Tools/kill_stuck_unity.ps1) or
    /// the machine restarts.
    /// <c>TerminateProcess</c> on itself skips those hooks (and Unity's <c>quitting</c> event). In an open editor this is the
    /// ordinary exit.
    /// </summary>
    public static class BatchExit
    {
        public static void Quit(int code)
        {
            if (!Application.isBatchMode)
            {
                EditorApplication.Exit(code);
                return;
            }
            // (nothing is saved here: a caller that must keep its work saves it first — what a picture tool changed for its
            // pictures is dropped, as before; the editor's own save of the project settings on exit is skipped too)
#if UNITY_EDITOR_WIN
            System.Console.Out.Flush();
            System.Threading.Thread.Sleep(300); // (the log's writer: the last lines reach the file)
            TerminateProcess(GetCurrentProcess(), (uint)code);
#endif
            EditorApplication.Exit(code);
        }

#if UNITY_EDITOR_WIN
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern System.IntPtr GetCurrentProcess();
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool TerminateProcess(System.IntPtr process, uint code);
#endif
    }
}
