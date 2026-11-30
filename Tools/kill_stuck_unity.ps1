# Ends a Unity that finished its work but hangs in its own shutdown (2026-11-30: a thread spinning in Unity.dll after the
# exit has begun — TerminateProcess is refused, "no running instance"). Ending its threads lets the exit finish.
# Usage: powershell -NoProfile -File Tools/kill_stuck_unity.ps1 <pid>
param([int]$ProcessId)
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class StuckThreads {
  [DllImport("kernel32.dll", SetLastError=true)] public static extern IntPtr OpenThread(int access, bool inherit, int id);
  [DllImport("kernel32.dll", SetLastError=true)] public static extern bool TerminateThread(IntPtr thread, uint code);
  [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
}
"@
$p = Get-Process -Id $ProcessId -ErrorAction SilentlyContinue
if ($null -eq $p) { Write-Output "no process $ProcessId"; exit 0 }
foreach ($t in $p.Threads) {
  $h = [StuckThreads]::OpenThread(0x0001, $false, $t.Id)   # THREAD_TERMINATE
  if ($h -ne [IntPtr]::Zero) { [void][StuckThreads]::TerminateThread($h, 1); [void][StuckThreads]::CloseHandle($h) }
}
Start-Sleep -Seconds 2
if (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue) { Write-Output "process $ProcessId still there" } else { Write-Output "process $ProcessId gone" }
