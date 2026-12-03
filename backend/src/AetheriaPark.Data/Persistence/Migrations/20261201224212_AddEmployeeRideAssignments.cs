using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AetheriaPark.Data.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployeeRideAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_employees_document_active",
                table: "employees");

            migrationBuilder.DropIndex(
                name: "ux_employees_email_active",
                table: "employees");

            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX ux_employees_document_active "
                + "ON employees (lower(document_number)) WHERE deleted_at IS NULL");
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX ux_employees_email_active "
                + "ON employees (lower(email)) WHERE deleted_at IS NULL");

            migrationBuilder.CreateTable(
                name: "employee_rides",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ride_id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_employee_rides", x => x.id);
                    table.ForeignKey(
                        name: "FK_employee_rides_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_employee_rides_rides_ride_id",
                        column: x => x.ride_id,
                        principalTable: "rides",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_employee_rides_ride_id",
                table: "employee_rides",
                column: "ride_id");

            migrationBuilder.CreateIndex(
                name: "ux_employee_rides_employee_ride_active",
                table: "employee_rides",
                columns: new[] { "employee_id", "ride_id" },
                unique: true,
                filter: "deleted_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "employee_rides");

            migrationBuilder.Sql("DROP INDEX IF EXISTS ux_employees_document_active");
            migrationBuilder.Sql("DROP INDEX IF EXISTS ux_employees_email_active");

            migrationBuilder.CreateIndex(
                name: "ux_employees_document_active",
                table: "employees",
                column: "document_number",
                unique: true,
                filter: "deleted_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_employees_email_active",
                table: "employees",
                column: "email",
                unique: true,
                filter: "deleted_at IS NULL");
        }
    }
}
