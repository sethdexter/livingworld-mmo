$out = ".\reviews\keep-check.txt"
Set-Content -LiteralPath $out -Value "" -NoNewline
& {
    $dir = "$env:APPDATA\Godot\app_userdata\Living World\lands"
    function L($t) { "== $t" ; if (Test-Path $dir) { Get-ChildItem $dir | ForEach-Object { "{0}  {1} bytes  {2:HH:mm:ss}" -f $_.Name, $_.Length, $_.LastWriteTime } } else { "no lands folder" } }
    Get-Process LivingWorld* -ErrorAction SilentlyContinue | ForEach-Object {
        $proc = $_
        $null = $proc.CloseMainWindow()
        $null = $proc.WaitForExit(20000)
        "left over process closed, graceful=$($proc.HasExited)"
    }
    L "before"
    foreach ($n in 1..2) {
        $p = Start-Process ".\Living World\LivingWorld.exe" -PassThru
        Start-Sleep 35
        $ok = $p.CloseMainWindow()
        $done = $p.WaitForExit(30000)
        "run $n`: close asked=$ok exited=$done code=$($p.ExitCode)"
        if (-not $done) { "had to stop it"; $p.Kill() }
        L "after run $n"
    }
    $log = "$env:APPDATA\Godot\app_userdata\Living World\logs\godot.log"
    if (Test-Path $log) { "== log"; Get-Content $log -Tail 12 | ForEach-Object { $_ -replace [regex]::Escape($env:USERNAME), '<user>' } }
} *>> $out
