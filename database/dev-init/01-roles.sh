#!/bin/sh
# Runs once, on the first start of an empty data volume (docker-entrypoint-initdb.d).
# Creates the least-privilege roles described in docs/arquitectura-harrys.md:
#   harrys_owner - owns the database and schema; used only for migrations.
#   harrys_app   - data access only; used by the running API.
set -e

psql -v ON_ERROR_STOP=1 \
  --username "$POSTGRES_USER" \
  --dbname "$POSTGRES_DB" \
  -v owner_pw="$HARRYS_OWNER_PASSWORD" \
  -v app_pw="$HARRYS_APP_PASSWORD" \
  -v db="$POSTGRES_DB" <<'SQL'
CREATE ROLE harrys_owner LOGIN PASSWORD :'owner_pw';
CREATE ROLE harrys_app LOGIN PASSWORD :'app_pw';

ALTER DATABASE :"db" OWNER TO harrys_owner;
REVOKE ALL ON DATABASE :"db" FROM PUBLIC;
GRANT CONNECT ON DATABASE :"db" TO harrys_owner, harrys_app;

ALTER SCHEMA public OWNER TO harrys_owner;
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO harrys_app;

-- Tables and sequences created later by harrys_owner (migrations) are usable by harrys_app.
-- Immutable tables (registro_auditoria, movimiento_inventario) are excluded by their migration,
-- which runs REVOKE UPDATE, DELETE ... FROM harrys_app (ADR-08).
ALTER DEFAULT PRIVILEGES FOR ROLE harrys_owner IN SCHEMA public
  GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO harrys_app;
ALTER DEFAULT PRIVILEGES FOR ROLE harrys_owner IN SCHEMA public
  GRANT USAGE, SELECT ON SEQUENCES TO harrys_app;

-- PS-37: bound runaway queries and idle transactions of the application role.
ALTER ROLE harrys_app SET statement_timeout = '10s';
ALTER ROLE harrys_app SET idle_in_transaction_session_timeout = '30s';
SQL
