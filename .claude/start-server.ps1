# Lo ejecuta el hook SessionStart: arranca la web (ASP.NET Core) en segundo plano
# si todavía no hay nada escuchando en el puerto. Los datos los pide a FEP.Api (http://localhost:5125 en desarrollo);
# si la API no está arrancada, la web sale con los datos de respaldo.
param([int]$Port = 5080)

$busy = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue
if ($busy) {
  Write-Output "Web ya activa en http://localhost:$Port/"
  exit 0
}

$raiz = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Start-Process dotnet -WindowStyle Hidden -WorkingDirectory $raiz -ArgumentList @(
  'run', '--project', 'src/FEP.Web', '--launch-profile', 'http'
)
Write-Output "Web arrancando en http://localhost:$Port/"
