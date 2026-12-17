-- Apply only to an existing pilot role, after applying the feature migrations.
BEGIN;
GRANT SELECT, INSERT, UPDATE ON TABLE public."OutboxMessages" TO fintrack_runtime;
GRANT SELECT, INSERT ON TABLE public."CsvReports" TO fintrack_runtime;
GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE public."PushSubscriptions", public."NotificationPreferences" TO fintrack_runtime;
GRANT SELECT ON TABLE public."UserNotifications" TO fintrack_runtime;
GRANT UPDATE ("ReadAt") ON TABLE public."UserNotifications" TO fintrack_runtime;
GRANT SELECT ("Id", "PushSubscriptionId", "Status") ON TABLE public."NotificationDeliveries" TO fintrack_runtime;
GRANT UPDATE ("Status") ON TABLE public."NotificationDeliveries" TO fintrack_runtime;
GRANT INSERT ("Id", "UserId", "Type", "Title", "Body", "ActionPath", "DeduplicationKey",
    "SourceEventId", "SourceCorrelationId", "CreatedAt", "ExpiresAt") ON TABLE public."UserNotifications" TO fintrack_runtime;
COMMIT;
