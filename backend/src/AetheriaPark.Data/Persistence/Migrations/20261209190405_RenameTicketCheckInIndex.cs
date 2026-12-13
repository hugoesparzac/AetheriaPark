using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AetheriaPark.Data.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RenameTicketCheckInIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "ALTER INDEX IF EXISTS \"IX_tickets_checked_in_by_employee_id\" "
                    + "RENAME TO \"ix_tickets_checked_in_by_employee_id\";");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "ALTER INDEX IF EXISTS \"ix_tickets_checked_in_by_employee_id\" "
                    + "RENAME TO \"IX_tickets_checked_in_by_employee_id\";");
        }
    }
}
