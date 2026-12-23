#!/bin/bash
# Cria (ou atualiza) o usuário que a API usa: sem superusuário, dono só do banco do Progride.
# Roda sozinho num banco novo. Num banco que já existe:
#   docker compose exec db bash /docker-entrypoint-initdb.d/10-usuario-da-api.sh
set -euo pipefail
: "${API_DB_PASSWORD:?defina API_DB_PASSWORD}"

psql -v ON_ERROR_STOP=1 -q -U "$POSTGRES_USER" -d "$POSTGRES_DB" <<'SQL'
\getenv senha API_DB_PASSWORD
\getenv banco POSTGRES_DB
BEGIN;
SELECT 'CREATE ROLE progride_api LOGIN' WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'progride_api') \gexec
ALTER ROLE progride_api NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION PASSWORD :'senha';
REVOKE CONNECT ON DATABASE :"banco" FROM PUBLIC;
ALTER DATABASE :"banco" OWNER TO progride_api;

-- Passa para ele os schemas dos módulos que já existirem (as migrations alteram as próprias tabelas).
DO $$
DECLARE r record;
BEGIN
  FOR r IN SELECT nspname FROM pg_namespace
           WHERE nspname IN ('identidade','catalogo','academia','treino','progressao','avaliacao','ia','plataforma') LOOP
    EXECUTE format('ALTER SCHEMA %I OWNER TO progride_api', r.nspname);
  END LOOP;
  FOR r IN SELECT n.nspname, c.relname FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
           WHERE c.relkind IN ('r','p','v','m') AND n.nspname IN
             ('identidade','catalogo','academia','treino','progressao','avaliacao','ia','plataforma') LOOP
    EXECUTE format('ALTER TABLE %I.%I OWNER TO progride_api', r.nspname, r.relname);
  END LOOP;
END $$;
COMMIT;
SQL
echo "Usuário progride_api pronto."
