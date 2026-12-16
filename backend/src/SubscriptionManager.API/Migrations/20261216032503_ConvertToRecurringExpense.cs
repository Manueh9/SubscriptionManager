// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SubscriptionManager.API.Migrations
{
    /// <inheritdoc />
    // Hand-written, not the auto-generated scaffold — EF Core's diff saw two unrelated sets of
    // entities (Subscription/Category gone, RecurringExpense/ChargeRecord/ImportProfile/
    // AppSettings new) and would have dropped Subscriptions/Categories and created
    // RecurringExpenses empty, losing every existing row. This does the rename + data
    // conversion the spec (4.8) actually asks for instead. A single migration, as the spec
    // requires — safe only because DatabaseMigrationService backs up the real .db file before
    // ever calling Migrate() (see Persistence.es.md).
    public partial class ConvertToRecurringExpense : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Rename the table and the one column whose name changed outright.
            migrationBuilder.RenameTable(
                name: "Subscriptions",
                newName: "RecurringExpenses");

            migrationBuilder.RenameColumn(
                name: "Price",
                table: "RecurringExpenses",
                newName: "Amount");

            // 2. Add every column RecurringExpense has that Subscription didn't. NOT NULL ones
            // need a default so SQLite can add them to a table that may already have rows; the
            // data conversion below (step 3) overwrites every one of these defaults with the
            // real converted value.
            migrationBuilder.AddColumn<string>(name: "Kind", table: "RecurringExpenses", type: "TEXT", nullable: false, defaultValue: "Subscription");
            migrationBuilder.AddColumn<int>(name: "IntervalCount", table: "RecurringExpenses", type: "INTEGER", nullable: false, defaultValue: 1);
            migrationBuilder.AddColumn<string>(name: "IntervalUnit", table: "RecurringExpenses", type: "TEXT", nullable: false, defaultValue: "Month");
            migrationBuilder.AddColumn<string>(name: "AnchorDate", table: "RecurringExpenses", type: "TEXT", nullable: true);
            migrationBuilder.AddColumn<int>(name: "ActiveMonths", table: "RecurringExpenses", type: "INTEGER", nullable: true);
            migrationBuilder.AddColumn<string>(name: "AmountMode", table: "RecurringExpenses", type: "TEXT", nullable: false, defaultValue: "Fixed");
            migrationBuilder.AddColumn<decimal>(name: "AmountMin", table: "RecurringExpenses", type: "TEXT", precision: 10, scale: 2, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "AmountMax", table: "RecurringExpenses", type: "TEXT", precision: 10, scale: 2, nullable: true);
            migrationBuilder.AddColumn<string>(name: "CommitmentEndDate", table: "RecurringExpenses", type: "TEXT", nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "EarlyCancellationFee", table: "RecurringExpenses", type: "TEXT", precision: 10, scale: 2, nullable: true);
            migrationBuilder.AddColumn<string>(name: "PromoEndDate", table: "RecurringExpenses", type: "TEXT", nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "PriceAfterPromo", table: "RecurringExpenses", type: "TEXT", precision: 10, scale: 2, nullable: true);
            migrationBuilder.AddColumn<string>(name: "TrialEndDate", table: "RecurringExpenses", type: "TEXT", nullable: true);
            migrationBuilder.AddColumn<int>(name: "NoticeAmount", table: "RecurringExpenses", type: "INTEGER", nullable: true);
            migrationBuilder.AddColumn<string>(name: "NoticeUnit", table: "RecurringExpenses", type: "TEXT", nullable: true);
            migrationBuilder.AddColumn<bool>(name: "RemindBeforeCharge", table: "RecurringExpenses", type: "INTEGER", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<bool>(name: "RemindBeforeDeadline", table: "RecurringExpenses", type: "INTEGER", nullable: false, defaultValue: true);
            migrationBuilder.AddColumn<string>(name: "AccentColor", table: "RecurringExpenses", type: "TEXT", maxLength: 7, nullable: false, defaultValue: "#8C9BB4");
            migrationBuilder.AddColumn<string>(name: "Icon", table: "RecurringExpenses", type: "TEXT", maxLength: 20, nullable: false, defaultValue: "play");
            migrationBuilder.AddColumn<string>(name: "CatalogId", table: "RecurringExpenses", type: "TEXT", maxLength: 50, nullable: true);
            migrationBuilder.AddColumn<bool>(name: "IsDemo", table: "RecurringExpenses", type: "INTEGER", nullable: false, defaultValue: false);

            // 3. Convert the data (spec 4.8, point 4) — while BillingCycle, Status and CategoryId
            // still hold their old values/shape. SQLite has no real column-type enforcement
            // (type affinity only), so overwriting an INTEGER column (old Status) with TEXT
            // values, or a full-datetime TEXT column (StartDate/EndDate) with date-only TEXT,
            // needs no schema change — only the stored values change.
            migrationBuilder.Sql(
                """
                UPDATE "RecurringExpenses"
                SET
                    "Kind" = 'Subscription',
                    "AmountMode" = 'Fixed',
                    "IntervalCount" = 1,
                    "IntervalUnit" = CASE "BillingCycle" WHEN 0 THEN 'Day' WHEN 1 THEN 'Month' WHEN 2 THEN 'Year' END,
                    "AnchorDate" = date("StartDate"),
                    "StartDate" = date("StartDate"),
                    "EndDate" = date("EndDate"),
                    "Status" = CASE "Status" WHEN 0 THEN 'Active' WHEN 1 THEN 'Paused' WHEN 2 THEN 'Cancelled' END,
                    "AccentColor" = '#8C9BB4',
                    "Icon" = 'play',
                    "RemindBeforeCharge" = CASE "BillingCycle" WHEN 2 THEN 1 ELSE 0 END,
                    "RemindBeforeDeadline" = 1;
                """);

            // The old Category's name, appended to Description — the only way to not lose that
            // data once the Categories table (and the concept of a category) goes away below.
            migrationBuilder.Sql(
                """
                UPDATE "RecurringExpenses"
                SET "Description" = "Description" ||
                    CASE WHEN "Description" = '' THEN '' ELSE char(10) END ||
                    'Categoría anterior: ' || (SELECT "Name" FROM "Categories" WHERE "Categories"."Id" = "RecurringExpenses"."CategoryId")
                WHERE EXISTS (SELECT 1 FROM "Categories" WHERE "Categories"."Id" = "RecurringExpenses"."CategoryId");
                """);

            // 4. Drop what Category/BillingCycle leave behind (spec 4.8, point 5) — indexes
            // first, then the foreign key, then the columns, then the table itself.
            migrationBuilder.DropIndex(name: "IX_Subscriptions_Name_CategoryId", table: "RecurringExpenses");
            migrationBuilder.DropIndex(name: "IX_Subscriptions_CategoryId", table: "RecurringExpenses");

            migrationBuilder.DropForeignKey(
                name: "FK_Subscriptions_Categories_CategoryId",
                table: "RecurringExpenses");

            migrationBuilder.DropColumn(name: "BillingCycle", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "CategoryId", table: "RecurringExpenses");

            // 5. Create the three brand-new tables (spec 4.8, point 6), same shape as their
            // Configuration classes already describe.
            migrationBuilder.CreateTable(
                name: "AppSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PaydayDay = table.Column<int>(type: "INTEGER", nullable: true),
                    PaymentsPerYear = table.Column<int>(type: "INTEGER", nullable: false),
                    ExtraPayMonths = table.Column<int>(type: "INTEGER", nullable: false),
                    ReminderDaysBefore = table.Column<int>(type: "INTEGER", nullable: false),
                    ReminderHour = table.Column<int>(type: "INTEGER", nullable: false),
                    IsDemo = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ImportProfiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    HeaderSignature = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    DateColumn = table.Column<int>(type: "INTEGER", nullable: false),
                    ConceptColumn = table.Column<int>(type: "INTEGER", nullable: false),
                    AmountColumn = table.Column<int>(type: "INTEGER", nullable: true),
                    DebitColumn = table.Column<int>(type: "INTEGER", nullable: true),
                    CreditColumn = table.Column<int>(type: "INTEGER", nullable: true),
                    SignColumn = table.Column<int>(type: "INTEGER", nullable: true),
                    DateFormat = table.Column<string>(type: "TEXT", nullable: true),
                    DecimalSeparator = table.Column<char>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    LastUsedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportProfiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ChargeRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RecurringExpenseId = table.Column<int>(type: "INTEGER", nullable: false),
                    Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", precision: 10, scale: 2, nullable: false),
                    Source = table.Column<string>(type: "TEXT", nullable: false),
                    BankConcept = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    DedupKey = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    IsDemo = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChargeRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChargeRecords_RecurringExpenses_RecurringExpenseId",
                        column: x => x.RecurringExpenseId,
                        principalTable: "RecurringExpenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChargeRecords_RecurringExpenseId_DedupKey",
                table: "ChargeRecords",
                columns: new[] { "RecurringExpenseId", "DedupKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ImportProfiles_HeaderSignature",
                table: "ImportProfiles",
                column: "HeaderSignature",
                unique: true);

            // The single AppSettings row (spec 4.7/4.8 point 6) — defaults from the entity's
            // own constructor (Domain/Entities/AppSettings.cs): no payday configured, 12
            // payments, June+December as the (unused while PaymentsPerYear is 12) extra-pay
            // mask, a 7-day/9am reminder, not demo data.
            migrationBuilder.Sql(
                """
                INSERT INTO "AppSettings" ("Id", "PaydayDay", "PaymentsPerYear", "ExtraPayMonths", "ReminderDaysBefore", "ReminderHour", "IsDemo")
                VALUES (1, NULL, 12, 2080, 7, 9, 0);
                """);

            // 6. Rename PriceHistory's foreign key (spec 4.8, point 7).
            migrationBuilder.RenameColumn(
                name: "SubscriptionId",
                table: "PriceHistories",
                newName: "RecurringExpenseId");

            migrationBuilder.RenameIndex(
                name: "IX_PriceHistories_SubscriptionId",
                table: "PriceHistories",
                newName: "IX_PriceHistories_RecurringExpenseId");

            migrationBuilder.DropForeignKey(
                name: "FK_PriceHistories_Subscriptions_SubscriptionId",
                table: "PriceHistories");

            migrationBuilder.AddForeignKey(
                name: "FK_PriceHistories_RecurringExpenses_RecurringExpenseId",
                table: "PriceHistories",
                column: "RecurringExpenseId",
                principalTable: "RecurringExpenses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            // Dropping this needs its own transaction, with foreign-key enforcement off:
            // EF Core defers DropForeignKey/DropColumn on SQLite into one rebuild batched to
            // the very end of this migration (regardless of where they're written above), so
            // the FK from RecurringExpenses to Categories is still physically live right now.
            // A plain DropTable here fails with "FOREIGN KEY constraint failed". PRAGMA
            // foreign_keys is a no-op inside a transaction, so it only takes effect once the
            // migration's ambient transaction is explicitly closed first.
            migrationBuilder.Sql("COMMIT;");
            migrationBuilder.Sql("PRAGMA foreign_keys = 0;");
            migrationBuilder.Sql("DROP TABLE \"Categories\";");
            migrationBuilder.Sql("PRAGMA foreign_keys = 1;");
            migrationBuilder.Sql("BEGIN TRANSACTION;");
        }

        /// <inheritdoc />
        // Structure-only, and lossy by necessity: once this migration has run, RecurringExpense
        // rows can use features (multi-month intervals, ChargeRecord, Variable/Approximate
        // amounts...) that have no equivalent in the old Subscription shape. This Down()
        // recreates the old tables empty — safe to roll back an upgrade that hasn't gone live
        // yet, not a way to recover a production database that already has new-shape data.
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PriceHistories_RecurringExpenses_RecurringExpenseId",
                table: "PriceHistories");

            migrationBuilder.DropTable(name: "AppSettings");
            migrationBuilder.DropTable(name: "ChargeRecords");
            migrationBuilder.DropTable(name: "ImportProfiles");

            migrationBuilder.RenameColumn(
                name: "RecurringExpenseId",
                table: "PriceHistories",
                newName: "SubscriptionId");

            migrationBuilder.RenameIndex(
                name: "IX_PriceHistories_RecurringExpenseId",
                table: "PriceHistories",
                newName: "IX_PriceHistories_SubscriptionId");

            migrationBuilder.CreateTable(
                name: "Categories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, collation: "NOCASE")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Categories_Name",
                table: "Categories",
                column: "Name",
                unique: true);

            migrationBuilder.AddColumn<int>(name: "CategoryId", table: "RecurringExpenses", type: "INTEGER", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "BillingCycle", table: "RecurringExpenses", type: "INTEGER", nullable: false, defaultValue: 0);

            migrationBuilder.DropColumn(name: "Kind", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "IntervalCount", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "IntervalUnit", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "AnchorDate", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "ActiveMonths", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "AmountMode", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "AmountMin", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "AmountMax", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "CommitmentEndDate", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "EarlyCancellationFee", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "PromoEndDate", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "PriceAfterPromo", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "TrialEndDate", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "NoticeAmount", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "NoticeUnit", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "RemindBeforeCharge", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "RemindBeforeDeadline", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "AccentColor", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "Icon", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "CatalogId", table: "RecurringExpenses");
            migrationBuilder.DropColumn(name: "IsDemo", table: "RecurringExpenses");

            migrationBuilder.RenameColumn(
                name: "Amount",
                table: "RecurringExpenses",
                newName: "Price");

            migrationBuilder.RenameTable(
                name: "RecurringExpenses",
                newName: "Subscriptions");

            migrationBuilder.CreateIndex(
                name: "IX_Subscriptions_CategoryId",
                table: "Subscriptions",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Subscriptions_Name_CategoryId",
                table: "Subscriptions",
                columns: new[] { "Name", "CategoryId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Subscriptions_Categories_CategoryId",
                table: "Subscriptions",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PriceHistories_Subscriptions_SubscriptionId",
                table: "PriceHistories",
                column: "SubscriptionId",
                principalTable: "Subscriptions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
