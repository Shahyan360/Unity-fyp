using System;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// On the development laptop Unity's own "HIDInput" thread (it reads raw HID devices for the Input
/// System) spins at a full core whether or not anything is pressed: 99.5 % of a core with the game
/// idle behind another window, Unity 6000.6.2f1 on Windows 11 with an Intel HID event filter (2026-12-28).
/// Keyboard and mouse do not come through it. That core belongs to the local language model, the
/// voice and speech recognition, so the thread is moved to idle priority: it then runs only on time
/// nothing else wants. It is looked for again now and then because Unity can restart it.
/// </summary>
public sealed class LumenBackgroundThreadPriority : MonoBehaviour
{
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    private const uint SnapThread = 0x4, QueryLimited = 0x0800, SetLimited = 0x0400;
    private const int IdlePriority = -15;
    private float nextScan = 3f;
    private int lowered;

    [StructLayout(LayoutKind.Sequential)]
    private struct ThreadEntry { public uint size, usage, threadId, ownerProcessId; public int basePriority, deltaPriority; public uint flags; }
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool Thread32First(IntPtr snapshot, ref ThreadEntry entry);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool Thread32Next(IntPtr snapshot, ref ThreadEntry entry);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenThread(uint access, bool inherit, uint threadId);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
    [DllImport("kernel32.dll")] private static extern int GetThreadPriority(IntPtr thread);
    [DllImport("kernel32.dll")] private static extern bool SetThreadPriority(IntPtr thread, int priority);
    [DllImport("kernel32.dll")] private static extern int GetThreadDescription(IntPtr thread, out IntPtr description);
    [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr memory);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        var go = new GameObject("Background thread priority");
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        go.AddComponent<LumenBackgroundThreadPriority>();
    }

    private void Update()
    {
        if (Time.realtimeSinceStartup < nextScan) return;
        // Every few seconds at first (the thread starts once input is set up), then twice a minute.
        nextScan = Time.realtimeSinceStartup + (Time.realtimeSinceStartup < 60f ? 5f : 30f);
        try { LowerInputThread(); }
        catch (Exception e) { Debug.Log("[Threads] priority change unavailable: " + e.GetType().Name); enabled = false; }
    }

    private void LowerInputThread()
    {
        IntPtr snapshot = CreateToolhelp32Snapshot(SnapThread, 0);
        if (snapshot == IntPtr.Zero || snapshot == new IntPtr(-1)) return;
        try
        {
            uint self = GetCurrentProcessId();
            var entry = new ThreadEntry { size = (uint)Marshal.SizeOf<ThreadEntry>() };
            for (bool more = Thread32First(snapshot, ref entry); more; more = Thread32Next(snapshot, ref entry))
            {
                if (entry.ownerProcessId != self) continue;
                IntPtr thread = OpenThread(QueryLimited | SetLimited, false, entry.threadId);
                if (thread == IntPtr.Zero) continue;
                try
                {
                    if (GetThreadDescription(thread, out IntPtr text) < 0 || text == IntPtr.Zero) continue;
                    string name = Marshal.PtrToStringUni(text);
                    LocalFree(text);
                    if (name != "HIDInput" || GetThreadPriority(thread) == IdlePriority) continue;
                    if (SetThreadPriority(thread, IdlePriority) && lowered++ == 0) Debug.Log("[Threads] HIDInput moved to idle priority");
                }
                finally { CloseHandle(thread); }
            }
        }
        finally { CloseHandle(snapshot); }
    }
#endif
}
