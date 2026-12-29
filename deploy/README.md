# Progride na web — progride.nsisistemas.com.br

PC (Docker) ← Cloudflare Tunnel nomeado `progride` ← `https://progride.nsisistemas.com.br`

- `/` → PWA (app/dist, servido pelo nginx)
- `/api/` → API .NET
- Banco e MCP: só localhost, nunca no túnel.

## Publicar uma nova versão do app web

As animações 3D não ficam no git: `npm run publicar` copia as aprovadas de `assets-3d/saida` para `app/public/animacoes`.
Mudou o `deploy/nginx.conf`? Termine com `docker compose restart web`.

```powershell
cd assets-3d/visualizador; npm run publicar; cd ../..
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

## Senhas e usuário do banco

A API entra no banco como `progride_api` (sem superusuário); `progride` fica só para administração e backup.
Banco novo: basta preencher o `.env`. Banco que já existia (uma vez, depois de um backup):

1. No `.env`: `API_DB_PASSWORD` nova e `POSTGRES_PASSWORD` nova (`openssl rand -hex 24`).
2. `docker compose stop api` e `docker compose up -d db` (recria o contêiner; os dados ficam no volume).
3. `docker compose exec db bash /docker-entrypoint-initdb.d/10-usuario-da-api.sh`
4. Trocar a senha do administrador, porque o `.env` só vale na criação do banco:
   `docker compose exec db psql -U progride -d progride -c "\password progride"`
5. `docker compose up -d --build`

`CADASTRO_ABERTO=false` no `.env` impede contas novas (vale após `docker compose up -d api`).

## Backup do banco

`.\deploy\backup.ps1` grava um arquivo em `backups/` (fora do git) e mantém os 30 mais recentes.
Use `-Destino` para salvar em outro disco ou pasta sincronizada. Para rodar todo dia às 3h:

```powershell
schtasks /create /tn "Progride backup" /sc daily /st 03:00 /tr "powershell -NoProfile -ExecutionPolicy Bypass -File D:\MeusProjetos\Progride\deploy\backup.ps1"
```

Restaurar (apaga os dados atuais do banco):

```powershell
docker compose stop api
docker compose cp backups\<arquivo>.dump db:/tmp/r.dump
docker compose exec db pg_restore -U progride -d progride --clean --if-exists /tmp/r.dump
docker compose exec db bash /docker-entrypoint-initdb.d/10-usuario-da-api.sh
docker compose start api
```

## Personal com IA (servidor MCP)

Roda neste PC e fala com a API local. Nunca vai para o túnel. Uma vez, no PowerShell, na raiz do projeto:

```powershell
$mcp = "$env:LOCALAPPDATA\Progride.Mcp\app"
dotnet publish src/Progride.Mcp -c Release -o $mcp
& "$mcp\Progride.Mcp.exe" entrar          # pede e-mail e senha; a senha não é guardada
claude mcp add --scope user progride -- "$mcp\Progride.Mcp.exe"
```

Depois, numa conversa nova do Claude: "quero falar com o meu personal". `Progride.Mcp.exe sair` encerra a sessão deste PC. Para atualizar, feche as conversas que o usam e repita o `dotnet publish`.

## Desfazer

```powershell
cloudflared service uninstall   # se instalou como serviço
cloudflared tunnel delete progride
```

Depois apagar o registro DNS `progride` e a Redirect Rule no painel, e remover o serviço `web` do docker-compose.
