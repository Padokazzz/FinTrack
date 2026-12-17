-- Run as the migration administrator after creating a LOGIN role fintrack_worker
-- and applying the application migrations on the target database.
BEGIN;
GRANT USAGE ON SCHEMA public TO fintrack_worker;
GRANT SELECT ON TABLE
    public."__EFMigrationsHistory", public."Users", public."Transactions",
    public."Accounts", public."Categories", public."MarketAlerts"
TO fintrack_worker;
GRANT SELECT, INSERT ON TABLE
    public."ExperienceEvents", public."MarketAlertOccurrences"
TO fintrack_worker;
GRANT SELECT, UPDATE, DELETE ON TABLE public."CsvReports" TO fintrack_worker;
-- FOR UPDATE on an alert requires an UPDATE privilege in PostgreSQL.
GRANT UPDATE ("Id") ON TABLE public."MarketAlerts" TO fintrack_worker;
GRANT SELECT, INSERT ON TABLE public."UserNotifications" TO fintrack_worker;
GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE public."NotificationDeliveries" TO fintrack_worker;
GRANT SELECT ON TABLE public."NotificationPreferences", public."PushSubscriptions" TO fintrack_worker;
GRANT UPDATE ("FailureCount", "LastSuccessAt", "DisabledAt", "DisabledReason") ON TABLE public."PushSubscriptions" TO fintrack_worker;
GRANT INSERT ON TABLE public."OutboxMessages" TO fintrack_worker;
COMMIT;
