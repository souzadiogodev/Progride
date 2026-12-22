# Progride na web — progride.nsisistemas.com.br

PC (Docker) ← Cloudflare Tunnel nomeado `progride` ← `https://progride.nsisistemas.com.br`

- `/` → PWA (app/dist, servido pelo nginx)
- `/api/` → API .NET
- Banco e MCP: só localhost, nunca no túnel.

## Publicar uma nova versão do app web

```powershell
cd app
$env:EXPO_PUBLIC_API_URL="https://progride.nsisistemas.com.br/api"; npx expo export --platform web
cd ..
docker compose up -d
```

## Túnel (feito uma vez)

```powershell
cloudflared tunnel login                       # escolher nsisistemas.com.br
cloudflared tunnel create progride
cloudflared tunnel route dns progride progride.nsisistemas.com.br
```

`%USERPROFILE%\.cloudflared\config.yml`:

```yaml
tunnel: progride
credentials-file: C:\Users\<usuario>\.cloudflared\<id>.json
ingress:
  - hostname: progride.nsisistemas.com.br
    service: http://localhost:8090
  - service: http_status:404
```

Rodar manualmente: `cloudflared tunnel run progride`.

### Serviço do Windows (sobe com o PC) — PowerShell como administrador

O serviço roda como LocalSystem e não lê o `.cloudflared` do usuário:

```powershell
$dir = "C:\Windows\System32\config\systemprofile\.cloudflared"
New-Item -ItemType Directory -Force $dir | Out-Null
Copy-Item "$env:USERPROFILE\.cloudflared\<id>.json" $dir
# criar $dir\config.yml igual ao de cima, com credentials-file apontando para $dir
cloudflared service install
$exe = '"C:\Program Files (x86)\cloudflared\cloudflared.exe"'
Set-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Services\cloudflared" ImagePath "$exe --config `"$dir\config.yml`" --logfile `"$dir\servico.log`" tunnel run"
Start-Service cloudflared
```

Sem o `ImagePath` explícito o serviço não inicia. Log em `$dir\servico.log`.

Redirect Rule opcional no painel: `nsisistemas.com.br/progride*` → `https://progride.nsisistemas.com.br` (302).

## Desfazer

```powershell
cloudflared service uninstall   # se instalou como serviço
cloudflared tunnel delete progride
```

Depois apagar o registro DNS `progride` e a Redirect Rule no painel, e remover o serviço `web` do docker-compose.
