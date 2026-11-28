-- Rôle applicatif restreint : il NE contourne PAS la Row-Level Security.
-- Le rôle « agent24 » (propriétaire, superutilisateur en dev) sert uniquement aux migrations.
-- Exécuté automatiquement à la première création du volume PostgreSQL. Sur un volume existant :
--   docker compose exec -T postgres psql -U agent24 -d agent24 -f /docker-entrypoint-initdb.d/01-roles.sql
DO $$
BEGIN
    IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'agent24_app') THEN
        CREATE ROLE agent24_app LOGIN PASSWORD 'agent24_app_dev_password'
            NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS;
    END IF;
END
$$;

-- Rôle du relais d'outbox : lit tous les tenants, uniquement sur les tables outbox et inbox
-- (droits accordés par MessagingSchema.Script). Ne contourne pas la RLS ailleurs.
DO $$
BEGIN
    IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'agent24_relay') THEN
        CREATE ROLE agent24_relay LOGIN PASSWORD 'agent24_relay_dev_password'
            NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS;
    END IF;
END
$$;

-- Rôle de résolution du tenant au login (sans connexion possible) : il détient des fonctions SECURITY DEFINER
-- qui ne renvoient qu'un identifiant de tenant (voir TenancySchema). Créé aussi par `db:migrate`.
DO $$
BEGIN
    IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'agent24_auth') THEN
        CREATE ROLE agent24_auth NOLOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS;
    END IF;
END
$$;

GRANT CONNECT ON DATABASE agent24 TO agent24_app, agent24_relay;
