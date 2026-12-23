# Cópia do banco do Progride (o histórico de treino vive só no volume do Docker).
# Uso: .\deploy\backup.ps1 [-Destino D:\Backups\Progride] [-Manter 30]
# Restaurar: ver deploy/README.md
param(
    [string]$Destino = (Join-Path $PSScriptRoot '..\backups'),
    [int]$Manter = 30
)
$ErrorActionPreference = 'Stop'
$raiz = Resolve-Path (Join-Path $PSScriptRoot '..')
# Caminho completo: um -Destino relativo vale a partir de onde o script foi chamado
$Destino = (New-Item -ItemType Directory -Force $Destino).FullName
$nome = "progride-$(Get-Date -Format 'yyyyMMdd-HHmmss').dump"
$arquivo = Join-Path $Destino $nome

Push-Location $raiz
try {
    # Gera dentro do contêiner e copia: redirecionar binário no PowerShell 5.1 corrompe o arquivo.
    docker compose exec -T db pg_dump -U progride -d progride -Fc -f "/tmp/$nome"
    if ($LASTEXITCODE -ne 0) { throw 'pg_dump falhou.' }
    docker compose cp "db:/tmp/$nome" $arquivo
    if ($LASTEXITCODE -ne 0) { throw 'Não foi possível copiar o backup.' }
    docker compose exec -T db rm "/tmp/$nome"
}
finally { Pop-Location }

if ((Get-Item $arquivo).Length -eq 0) { throw 'Backup vazio.' }
Get-ChildItem $Destino -Filter 'progride-*.dump' | Sort-Object Name -Descending | Select-Object -Skip $Manter | Remove-Item
Write-Output "Backup salvo em $arquivo"
