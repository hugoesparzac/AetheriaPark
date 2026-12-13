using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AetheriaPark.Data.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesAndTickets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "sales",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    buyer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sale_date = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    total_amount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sales", x => x.id);
                    table.CheckConstraint("ck_sales_total_amount_non_negative", "total_amount >= 0");
                    table.ForeignKey(
                        name: "FK_sales_buyers_buyer_id",
                        column: x => x.buyer_id,
                        principalTable: "buyers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_sales_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tickets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sale_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ride_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ticket_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    usage_date = table.Column<DateOnly>(type: "date", nullable: false),
                    usage_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    reschedule_count = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    checked_in_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    checked_in_by_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tickets", x => x.id);
                    table.CheckConstraint("ck_tickets_checked_in_pair", "(checked_in_at IS NULL) = (checked_in_by_employee_id IS NULL)");
                    table.CheckConstraint("ck_tickets_reschedule_count", "reschedule_count IN (0, 1)");
                    table.CheckConstraint("ck_tickets_unit_price_non_negative", "unit_price >= 0");
                    table.ForeignKey(
                        name: "FK_tickets_employees_checked_in_by_employee_id",
                        column: x => x.checked_in_by_employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_tickets_rides_ride_id",
                        column: x => x.ride_id,
                        principalTable: "rides",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_tickets_sales_sale_id",
                        column: x => x.sale_id,
                        principalTable: "sales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sales_buyer_sale_date",
                table: "sales",
                columns: new[] { "buyer_id", "sale_date" });

            migrationBuilder.CreateIndex(
                name: "ix_sales_employee_id",
                table: "sales",
                column: "employee_id");

            migrationBuilder.CreateIndex(
                name: "ix_sales_sale_date",
                table: "sales",
                column: "sale_date");

            migrationBuilder.CreateIndex(
                name: "ix_tickets_checked_in_by_employee_id",
                table: "tickets",
                column: "checked_in_by_employee_id");

            migrationBuilder.CreateIndex(
                name: "ix_tickets_ride_id",
                table: "tickets",
                column: "ride_id");

            migrationBuilder.CreateIndex(
                name: "ix_tickets_ride_slot_active",
                table: "tickets",
                columns: new[] { "ride_id", "usage_date", "usage_time" },
                filter: "deleted_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tickets_sale_id",
                table: "tickets",
                column: "sale_id");

            migrationBuilder.CreateIndex(
                name: "ux_tickets_ticket_code",
                table: "tickets",
                column: "ticket_code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tickets");

            migrationBuilder.DropTable(
                name: "sales");
        }
    }
}
