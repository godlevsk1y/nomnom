#!/usr/bin/env bash
set -euo pipefail

# The official entrypoint runs this only when PGDATA is empty.
required=(POSTGRES_USER POSTGRES_DB POSTGRES_PASSWORD)
for service in AUTH CATALOG FILE; do
    required+=("${service}_DB_NAME" "${service}_DB_USER" "${service}_DB_PASSWORD")
done
for setting in "${required[@]}"; do
    if [[ -z "${!setting:-}" ]]; then
        printf 'Missing required initialization setting: %s\n' "$setting" >&2
        exit 1
    fi
    if [[ "$setting" != *_PASSWORD ]]; then
        value="${!setting}"
        if [[ ! "$value" =~ ^[a-z_][a-z0-9_]*$ || ${#value} -gt 63 || "$value" == pg_* ]]; then
            printf 'Invalid identifier in initialization setting: %s\n' "$setting" >&2
            exit 1
        fi
    fi
done

# Validate every identity before creating any role or database.
roles=("$POSTGRES_USER")
databases=("$POSTGRES_DB" postgres template0 template1)
for service in AUTH CATALOG FILE; do
    role_setting="${service}_DB_USER"
    database_setting="${service}_DB_NAME"
    for existing in "${roles[@]}"; do
        if [[ "${!role_setting}" == "$existing" ]]; then
            printf 'Initialization requires a distinct role: %s\n' "$role_setting" >&2
            exit 1
        fi
    done
    for existing in "${databases[@]}"; do
        if [[ "${!database_setting}" == "$existing" ]]; then
            printf 'Initialization requires a distinct database: %s\n' "$database_setting" >&2
            exit 1
        fi
    done
    roles+=("${!role_setting}")
    databases+=("${!database_setting}")
done

for service in AUTH CATALOG FILE; do
    database_setting="${service}_DB_NAME"
    role_setting="${service}_DB_USER"
    password_setting="${service}_DB_PASSWORD"
    export POSTGRES_SERVICE_DB_NAME="${!database_setting}"
    export POSTGRES_SERVICE_DB_USER="${!role_setting}"
    export POSTGRES_SERVICE_DB_PASSWORD="${!password_setting}"

    # Read secrets from the environment, never from SQL command arguments.
    # Suppress failed SQL text in both client output and server statement logs.
    if ! PGOPTIONS='-c log_statement=none -c log_min_error_statement=panic' \
        psql -X --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
        --set ON_ERROR_STOP=1 >/dev/null 2>&1 <<'SQL'
\getenv database_name POSTGRES_SERVICE_DB_NAME
\getenv role_name POSTGRES_SERVICE_DB_USER
\getenv role_password POSTGRES_SERVICE_DB_PASSWORD
SELECT format(
    'CREATE ROLE %I LOGIN PASSWORD %L NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS',
    :'role_name', :'role_password'
) \gexec
SELECT format('CREATE DATABASE %I OWNER %I', :'database_name', :'role_name') \gexec
SELECT format('REVOKE ALL ON DATABASE %I FROM PUBLIC', :'database_name') \gexec
SQL
    then
        printf 'Database provisioning failed for %s; check initialization configuration.\n' "$service" >&2
        exit 1
    fi
done

unset POSTGRES_SERVICE_DB_NAME POSTGRES_SERVICE_DB_USER POSTGRES_SERVICE_DB_PASSWORD
