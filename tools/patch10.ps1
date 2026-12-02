$ErrorActionPreference='Stop'
$log="$env:TEMP\ae-patch10.log"
Remove-Item $log -EA 0
function L($s){ Add-Content $log ((Get-Date).ToString('HH:mm:ss.fff') + ' ' + $s) }
L "start"
$cs = @'
using System;
using System.Reflection;
using System.Runtime.InteropServices;

public static class Patcher
{
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool VirtualProtect(IntPtr a, UIntPtr s, uint p, out uint o);
    [DllImport("kernel32.dll")]
    static extern bool FlushInstructionCache(IntPtr h, IntPtr a, UIntPtr s);
    [DllImport("kernel32.dll")]
    static extern IntPtr GetCurrentProcess();

    public static string Log = "";

    static bool W(IntPtr p, byte[] code)
    {
        uint old;
        if (!VirtualProtect(p, (UIntPtr)code.Length, 0x40, out old)) return false;
        Marshal.Copy(code, 0, p, code.Length);
        VirtualProtect(p, (UIntPtr)code.Length, old, out old);
        FlushInstructionCache(GetCurrentProcess(), p, (UIntPtr)code.Length);
        return true;
    }

    public static int Patch(Assembly asm)
    {
        int n = 0;
        Type[] types;
        try { types = asm.GetTypes(); }
        catch (ReflectionTypeLoadException e) { types = e.Types; }
        foreach (Type t in types)
        {
            if (t == null || t.FullName == null) continue;
            if (t.FullName.IndexOf("AirExplorer.Services.ServiceServer") != 0) continue;
            MethodInfo[] ms;
            try { ms = t.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance|BindingFlags.DeclaredOnly); }
            catch { continue; }
            foreach (MethodInfo m in ms)
            {
                if (m.IsAbstract || m.IsGenericMethodDefinition) continue;
                byte[] code = null;
                if (m.ReturnType == typeof(bool)) code = new byte[] { 0xB0, 0x01, 0xC3 };
                else if (m.ReturnType == typeof(void)) continue;
                else if (m.ReturnType == typeof(string)) continue;
                else if (!m.ReturnType.IsValueType) code = new byte[] { 0x33, 0xC0, 0xC3 };
                if (code == null) continue;
                try
                {
                    System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle);
                    IntPtr p = m.MethodHandle.GetFunctionPointer();
                    if (W(p, code)) { n++; Log += "\n  patched " + t.Name + "::" + m.Name + " -> " + m.ReturnType.Name; }
                }
                catch { }
            }
        }
        return n;
    }
}
'@
Add-Type -TypeDefinition $cs -Language CSharp -ReferencedAssemblies System.dll
$asm=[Reflection.Assembly]::LoadFile("C:\Program Files\AirExplorer\AirExplorer.exe")
L "loaded"
try { $null = $asm.GetTypes() } catch { L ("types-ex " + $_.Exception.GetType().Name) }
L "types ok"
$n=[Patcher]::Patch($asm)
L "patched=$n"
Add-Content $log ([Patcher]::Log)
$ep=$asm.EntryPoint
L ("entry=" + $ep.DeclaringType.FullName + "::" + $ep.Name)
$thread = New-Object System.Threading.Thread([System.Threading.ThreadStart]{
    try { $null = $ep.Invoke($null, @([string[]]@())) ; L "main returned" } catch { L ("main EX " + $_.Exception.InnerException) }
})
$thread.SetApartmentState([System.Threading.ApartmentState]::STA)
$thread.IsBackground = $true
$thread.Start()
for($i=1;$i -le 24;$i++){
  Start-Sleep -Milliseconds 500
  $p = Get-Process -Id $PID
  $w = $p.MainWindowTitle
  L ("t=" + ($i*500) + "ms window=[" + $w + "] threads=" + $p.Threads.Count)
  if ($w -ne '') { L "WINDOW FOUND"; break }
}
L "done"
