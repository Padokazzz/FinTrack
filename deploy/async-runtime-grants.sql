-- Apply only to an existing pilot role, after applying the feature migrations.
BEGIN;
GRANT SELECT, INSERT, UPDATE ON TABLE public."OutboxMessages" TO fintrack_runtime;
GRANT SELECT, INSERT ON TABLE public."CsvReports" TO fintrack_runtime;
COMMIT;
