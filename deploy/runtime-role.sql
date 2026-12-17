-- Provision once in a dedicated pilot database, after applying EF migrations.
-- Run as the migration administrator through psql with ON_ERROR_STOP enabled.
BEGIN;
CREATE ROLE fintrack_runtime LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT;
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO fintrack_runtime;
GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE
  public."InvestmentAssets", public."InvestmentMovements", public."MarketObservations", public."MarketHistoricalPrices", public."MarketCatalogAssets", public."MarketCatalogCursors",
  public."InvestmentManualPrices", public."MarketFavorites",
  public."FinancialGoals", public."GoalAllocations", public."ExperienceEvents",
  public."FinancialJournalEntries", public."SocialProfiles", public."ProfileApplause", public."ProfileFollows",
  public."MarketAlerts", public."MarketAlertOccurrences",
    public."Users", public."Accounts", public."Categories", public."Transactions",
    public."OutboxMessages", public."CsvReports", public."Transfers", public."RefreshSessions", public."RecurringRules",
    public."RecurringOccurrences", public."SpendingBudgets", public."EmailVerifications"
TO fintrack_runtime;
GRANT SELECT, INSERT, UPDATE ON TABLE public."RecurrenceAmortizations" TO fintrack_runtime;
GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE public."PushSubscriptions", public."NotificationPreferences" TO fintrack_runtime;
GRANT SELECT ON TABLE public."UserNotifications" TO fintrack_runtime;
GRANT UPDATE ("ReadAt") ON TABLE public."UserNotifications" TO fintrack_runtime;
GRANT SELECT ("Id", "PushSubscriptionId", "Status") ON TABLE public."NotificationDeliveries" TO fintrack_runtime;
GRANT UPDATE ("Status") ON TABLE public."NotificationDeliveries" TO fintrack_runtime;
GRANT INSERT ("Id", "UserId", "Type", "Title", "Body", "ActionPath", "DeduplicationKey",
    "SourceEventId", "SourceCorrelationId", "CreatedAt", "ExpiresAt") ON TABLE public."UserNotifications" TO fintrack_runtime;
COMMIT;

-- psql prompts for the password without placing it in the SQL source.
\password fintrack_runtime
