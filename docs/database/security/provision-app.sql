\set ON_ERROR_STOP on
\set ECHO none
\set VERBOSITY terse
\getenv app_user DB_APP_USER
\getenv app_password DB_APP_PASSWORD

BEGIN;

-- Keep the provisioning statement out of connection-local PostgreSQL logs.
SET LOCAL log_statement = 'none';
SET LOCAL log_min_error_statement = 'panic';
SET LOCAL password_encryption = 'scram-sha-256';

\if :{?app_user}
\else
    \echo 'DB_APP_USER is required.'
    SELECT 1 / 0;
\endif
\if :{?app_password}
\else
    \echo 'DB_APP_PASSWORD is required.'
    SELECT 1 / 0;
\endif

SELECT :'app_user' ~ '^[a-z_][a-z0-9_]{0,62}$'
       AND :'app_user' !~ '^pg_'
       AND length(:'app_password') > 0
       AS app_config_valid
\gset
\if :app_config_valid
\else
    \echo 'The application role name or password is invalid.'
    SELECT 1 / 0;
\endif

-- Serialize creation/reconfiguration and only reuse a role created for this database.
SELECT pg_advisory_xact_lock(hashtextextended('residencias-app-role:' || :'app_user', 0));
SELECT NOT EXISTS (
    SELECT 1
    FROM pg_roles r
    WHERE r.rolname = :'app_user'
      AND (
          shobj_description(r.oid, 'pg_authid') IS DISTINCT FROM
              ('Residencias application role for ' || current_database())
          OR r.rolsuper OR r.rolcreatedb OR r.rolcreaterole OR r.rolreplication OR r.rolbypassrls
          OR EXISTS (SELECT 1 FROM pg_auth_members m WHERE m.member = r.oid)
          OR EXISTS (
              SELECT 1 FROM pg_shdepend d
              WHERE d.refclassid = 'pg_authid'::regclass AND d.refobjid = r.oid AND d.deptype = 'o'
          )
      )
) AS app_role_safe
\gset
\if :app_role_safe
\else
    \echo 'The selected role is already in use or has elevated privileges.'
    SELECT 1 / 0;
\endif

SELECT format('CREATE ROLE %I NOINHERIT', :'app_user')
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = :'app_user')
\gexec
SELECT format('COMMENT ON ROLE %I IS %L', :'app_user', 'Residencias application role for ' || current_database())
\gexec
SELECT format(
    'ALTER ROLE %I LOGIN NOINHERIT NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS PASSWORD %L',
    :'app_user', :'app_password'
)
\gexec
\unset app_password

SELECT current_database() AS app_database \gset
REVOKE ALL ON DATABASE :"app_database" FROM :"app_user";
GRANT CONNECT ON DATABASE :"app_database" TO :"app_user";
ALTER ROLE :"app_user" IN DATABASE :"app_database" SET search_path TO pg_catalog, public;
-- On clusters upgraded from PG 14 or earlier, PUBLIC could still create objects here.
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
REVOKE ALL ON SCHEMA public FROM :"app_user";
GRANT USAGE ON SCHEMA public TO :"app_user";

GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE
    public.careers, public.roles, public.role_permissions, public.user_roles, public.user_careers,
    public.advisors, public.advisor_departments, public.career_heads, public.students,
    public.student_requirement_statuses, public.student_blocks, public.companies,
    public.company_agreements, public.agreement_companies, public.projects,
    public.project_objectives, public.weekly_activities, public.weekly_progress,
    public.documents, public.evaluations, public.advisory_sessions, public.official_templates,
    public.official_template_versions, public.notifications, public.user_notification_reads,
    public.system_settings, public.login_control_completions TO :"app_user";
GRANT SELECT, INSERT ON TABLE public.eligibility_requirements TO :"app_user";
GRANT SELECT ON TABLE
    public.modules, public.permissions, public.vw_search_students, public.vw_search_users,
    public.vw_search_advisors, public.vw_search_projects, public.vw_search_companies,
    public.vw_search_careers, public.vw_search_roles, public.vw_search_official_templates,
    public.vw_search_documents, public.vw_search_notifications TO :"app_user";

-- The invoker-rights audit trigger needs insert and its serial sequence, never audit edits.
REVOKE ALL ON TABLE public.audit_logs FROM :"app_user";
GRANT INSERT ON TABLE public.audit_logs TO :"app_user";
GRANT USAGE ON SEQUENCE public.audit_logs_id_seq TO :"app_user";
COMMIT;
