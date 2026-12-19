$ErrorActionPreference='Stop'
$dst=(Resolve-Path 'pond_natural/player/Eco').Path
$src=(Resolve-Path 'work/pond-eco-check/PondEco.cs').Path
& 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /target:exe /platform:x64 /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll "/r:$dst\Microsoft.Web.WebView2.Core.dll" "/out:$dst\PondEco.exe" "$src"
if($LASTEXITCODE){throw 'Compilation failed'}
$server=Start-Process -PassThru -WindowStyle Hidden -FilePath "$dst\bridge\runtime\python.exe" -ArgumentList @('-I','-B','-X','utf8','server.py','--port','17995','--ephemeral') -WorkingDirectory "$dst\bridge"
try { Start-Sleep -Milliseconds 500
 & "$dst\PondEco.exe" selftest 17995
 if($LASTEXITCODE){throw "Native test returned $LASTEXITCODE"}
}finally{if(-not $server.HasExited){$server.Kill()}}
