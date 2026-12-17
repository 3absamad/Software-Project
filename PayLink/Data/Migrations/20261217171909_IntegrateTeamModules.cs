using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PayLink.Data.Migrations
{
    /// <inheritdoc />
    public partial class IntegrateTeamModules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "agent_commissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AgentAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CommissionRate = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    CommissionAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IsCredited = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_agent_commissions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "bill_inquiries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AgentAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BillerCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ServiceCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Subscriber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Fee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Commission = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ConsumedByPaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bill_inquiries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "billers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    protocol = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    timeout_seconds = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_billers", x => x.id);
                    table.CheckConstraint("CK_billers_timeout", "[timeout_seconds] > 0");
                });

            migrationBuilder.CreateTable(
                name: "event_outbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Payload = table.Column<string>(type: "nvarchar(max)", maxLength: 12000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DeadLetteredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    LastErrorCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    LockToken = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LockExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_event_outbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "fee_rules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FeeType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FixedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PercentageRate = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    MinFee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TieredThreshold = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TieredLowFee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TieredHighFee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fee_rules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "idempotency_records",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ResponseStatusCode = table.Column<int>(type: "int", nullable: true),
                    ResponseBody = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_idempotency_records", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "notification_deliveries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Channel = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Recipient = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_deliveries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "outbox_consumer_receipts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Consumer = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_consumer_receipts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "payment_resolution_sources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payment_resolution_sources", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "payment_retry_jobs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    BillerCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    UnknownEnteredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastAttemptAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payment_retry_jobs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "payments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InquiryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CustomerAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AgentAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BillerCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ServiceCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Subscriber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    BillAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ServiceFee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AgentCommission = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    State = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    BillerReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FailureReason = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    RetryCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DispatchedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CallbackDeadlineAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "promotions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BillerCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StartDate = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndDate = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PromotionalFee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_promotions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "reconciliation_batches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BillerCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    SettlementDate = table.Column<DateOnly>(type: "date", nullable: false),
                    IsComplete = table.Column<bool>(type: "bit", nullable: false),
                    FileHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reconciliation_batches", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "reconciliation_payment_events",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    BillerCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ServiceCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    State = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Fee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reconciliation_payment_events", x => x.EventId);
                });

            migrationBuilder.CreateTable(
                name: "biller_callbacks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    biller_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    callback_reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    payment_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    payload_snapshot = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_biller_callbacks", x => x.id);
                    table.ForeignKey(
                        name: "FK_biller_callbacks_billers_biller_id",
                        column: x => x.biller_id,
                        principalTable: "billers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "biller_services",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    biller_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    min_amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 5m),
                    max_amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 10000m),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_biller_services", x => x.id);
                    table.CheckConstraint("CK_biller_services_limits", "[min_amount] > 0 AND [max_amount] >= [min_amount]");
                    table.ForeignKey(
                        name: "FK_biller_services_billers_biller_id",
                        column: x => x.biller_id,
                        principalTable: "billers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "notification_attempts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeliveryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttemptNumber = table.Column<int>(type: "int", nullable: false),
                    Succeeded = table.Column<bool>(type: "bit", nullable: false),
                    ErrorCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    AttemptedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_attempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_notification_attempts_notification_deliveries_DeliveryId",
                        column: x => x.DeliveryId,
                        principalTable: "notification_deliveries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payment_history",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SequenceNo = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Actor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payment_history", x => x.Id);
                    table.ForeignKey(
                        name: "FK_payment_history_payments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reconciliation_records",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowNumber = table.Column<int>(type: "int", nullable: true),
                    Reference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Type = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reconciliation_records", x => x.Id);
                    table.ForeignKey(
                        name: "FK_reconciliation_records_reconciliation_batches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "reconciliation_batches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "service_input_fields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    service_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    field_name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    field_label = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    field_type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    is_required = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    validation_regex = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_service_input_fields", x => x.id);
                    table.ForeignKey(
                        name: "FK_service_input_fields_biller_services_service_id",
                        column: x => x.service_id,
                        principalTable: "biller_services",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "billers",
                columns: new[] { "id", "code", "created_at", "name", "protocol", "status", "timeout_seconds" },
                values: new object[,]
                {
                    { new Guid("30100000-0000-0000-0000-000000000001"), "ElectroCo", new DateTimeOffset(new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "ElectroCo", "REST_JSON", "ACTIVE", 10 },
                    { new Guid("30100000-0000-0000-0000-000000000002"), "AquaCo", new DateTimeOffset(new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "AquaCo", "SOAP_XML", "ACTIVE", 10 },
                    { new Guid("30100000-0000-0000-0000-000000000003"), "TopUpNet", new DateTimeOffset(new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "TopUpNet", "ASYNC_REST_CALLBACK", "ACTIVE", 10 }
                });

            migrationBuilder.InsertData(
                table: "fee_rules",
                columns: new[] { "Id", "FeeType", "FixedAmount", "MinFee", "PercentageRate", "ServiceCode", "TieredHighFee", "TieredLowFee", "TieredThreshold", "UpdatedAt" },
                values: new object[,]
                {
                    { new Guid("40100000-0000-0000-0000-000000000001"), "Fixed", 2.50m, 0m, 0m, "electricity", 0m, 0m, 0m, new DateTimeOffset(new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("40100000-0000-0000-0000-000000000002"), "Fixed", 2.50m, 0m, 0m, "water", 0m, 0m, 0m, new DateTimeOffset(new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("40100000-0000-0000-0000-000000000003"), "Percentage", 0m, 1.00m, 0.0150m, "mobile", 0m, 0m, 0m, new DateTimeOffset(new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("40100000-0000-0000-0000-000000000004"), "Tiered", 0m, 0m, 0m, "internet", 4.00m, 2.00m, 200.00m, new DateTimeOffset(new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                table: "biller_services",
                columns: new[] { "id", "biller_id", "code", "created_at", "max_amount", "min_amount", "name", "status" },
                values: new object[,]
                {
                    { new Guid("30200000-0000-0000-0000-000000000001"), new Guid("30100000-0000-0000-0000-000000000001"), "electricity", new DateTimeOffset(new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 10000m, 5m, "Electricity bill", "ACTIVE" },
                    { new Guid("30200000-0000-0000-0000-000000000002"), new Guid("30100000-0000-0000-0000-000000000002"), "water", new DateTimeOffset(new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 10000m, 5m, "Water bill", "ACTIVE" },
                    { new Guid("30200000-0000-0000-0000-000000000003"), new Guid("30100000-0000-0000-0000-000000000003"), "mobile", new DateTimeOffset(new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 10000m, 5m, "Mobile top-up", "ACTIVE" }
                });

            migrationBuilder.InsertData(
                table: "service_input_fields",
                columns: new[] { "id", "field_label", "field_name", "field_type", "is_required", "service_id", "validation_regex" },
                values: new object[,]
                {
                    { new Guid("30300000-0000-0000-0000-000000000001"), "Meter number", "meter_number", "string", true, new Guid("30200000-0000-0000-0000-000000000001"), "^[0-9]{10}$" },
                    { new Guid("30300000-0000-0000-0000-000000000002"), "Invoice reference", "invoice_reference", "string", true, new Guid("30200000-0000-0000-0000-000000000002"), null },
                    { new Guid("30300000-0000-0000-0000-000000000003"), "Phone number", "phone_number", "string", true, new Guid("30200000-0000-0000-0000-000000000003"), "^[0-9]{11}$" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_agent_commissions_AgentAccountId",
                table: "agent_commissions",
                column: "AgentAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_agent_commissions_PaymentId",
                table: "agent_commissions",
                column: "PaymentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_bill_inquiries_ConsumedByPaymentId",
                table: "bill_inquiries",
                column: "ConsumedByPaymentId",
                unique: true,
                filter: "[ConsumedByPaymentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_biller_callbacks_biller_id_callback_reference",
                table: "biller_callbacks",
                columns: new[] { "biller_id", "callback_reference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_biller_services_biller_id",
                table: "biller_services",
                column: "biller_id");

            migrationBuilder.CreateIndex(
                name: "IX_biller_services_code",
                table: "biller_services",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_billers_code",
                table: "billers",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_event_outbox_EventId",
                table: "event_outbox",
                column: "EventId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_event_outbox_ProcessedAt_DeadLetteredAt_LockExpiresAt_CreatedAt",
                table: "event_outbox",
                columns: new[] { "ProcessedAt", "DeadLetteredAt", "LockExpiresAt", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_fee_rules_ServiceCode",
                table: "fee_rules",
                column: "ServiceCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_idempotency_records_AccountId_IdempotencyKey",
                table: "idempotency_records",
                columns: new[] { "AccountId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_idempotency_records_PaymentId",
                table: "idempotency_records",
                column: "PaymentId",
                unique: true,
                filter: "[PaymentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_notification_attempts_DeliveryId_AttemptNumber",
                table: "notification_attempts",
                columns: new[] { "DeliveryId", "AttemptNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notification_deliveries_EventId_Channel",
                table: "notification_deliveries",
                columns: new[] { "EventId", "Channel" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_outbox_consumer_receipts_EventId_Consumer",
                table: "outbox_consumer_receipts",
                columns: new[] { "EventId", "Consumer" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payment_history_PaymentId_SequenceNo",
                table: "payment_history",
                columns: new[] { "PaymentId", "SequenceNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payment_resolution_sources_PaymentId_SourceId",
                table: "payment_resolution_sources",
                columns: new[] { "PaymentId", "SourceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payment_retry_jobs_PaymentId",
                table: "payment_retry_jobs",
                column: "PaymentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payment_retry_jobs_Status_NextAttemptAt",
                table: "payment_retry_jobs",
                columns: new[] { "Status", "NextAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "IX_payments_BillerCode_CreatedAt",
                table: "payments",
                columns: new[] { "BillerCode", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_payments_InquiryId",
                table: "payments",
                column: "InquiryId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payments_Reference",
                table: "payments",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payments_State_CallbackDeadlineAt",
                table: "payments",
                columns: new[] { "State", "CallbackDeadlineAt" });

            migrationBuilder.CreateIndex(
                name: "IX_promotions_BillerCode",
                table: "promotions",
                column: "BillerCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_reconciliation_batches_BillerCode_SettlementDate_FileHash",
                table: "reconciliation_batches",
                columns: new[] { "BillerCode", "SettlementDate", "FileHash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_reconciliation_payment_events_PaymentId_OccurredAt",
                table: "reconciliation_payment_events",
                columns: new[] { "PaymentId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_reconciliation_payment_events_Reference",
                table: "reconciliation_payment_events",
                column: "Reference");

            migrationBuilder.CreateIndex(
                name: "IX_reconciliation_records_BatchId_RowNumber",
                table: "reconciliation_records",
                columns: new[] { "BatchId", "RowNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_service_input_fields_service_id_field_name",
                table: "service_input_fields",
                columns: new[] { "service_id", "field_name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "agent_commissions");

            migrationBuilder.DropTable(
                name: "bill_inquiries");

            migrationBuilder.DropTable(
                name: "biller_callbacks");

            migrationBuilder.DropTable(
                name: "event_outbox");

            migrationBuilder.DropTable(
                name: "fee_rules");

            migrationBuilder.DropTable(
                name: "idempotency_records");

            migrationBuilder.DropTable(
                name: "notification_attempts");

            migrationBuilder.DropTable(
                name: "outbox_consumer_receipts");

            migrationBuilder.DropTable(
                name: "payment_history");

            migrationBuilder.DropTable(
                name: "payment_resolution_sources");

            migrationBuilder.DropTable(
                name: "payment_retry_jobs");

            migrationBuilder.DropTable(
                name: "promotions");

            migrationBuilder.DropTable(
                name: "reconciliation_payment_events");

            migrationBuilder.DropTable(
                name: "reconciliation_records");

            migrationBuilder.DropTable(
                name: "service_input_fields");

            migrationBuilder.DropTable(
                name: "notification_deliveries");

            migrationBuilder.DropTable(
                name: "payments");

            migrationBuilder.DropTable(
                name: "reconciliation_batches");

            migrationBuilder.DropTable(
                name: "biller_services");

            migrationBuilder.DropTable(
                name: "billers");
        }
    }
}
