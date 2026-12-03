using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AetheriaPark.Data.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCaseInsensitiveUsernameIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "DO $$ BEGIN "
                + "IF EXISTS (SELECT 1 FROM users WHERE deleted_at IS NULL "
                + "GROUP BY LOWER(username) HAVING COUNT(*) > 1) THEN "
                + "RAISE EXCEPTION 'Cannot create ux_users_username_active: duplicate active "
                + "usernames exist after case folding. Resolve duplicates before migrating.'; "
                + "END IF; END $$;");
            migrationBuilder.DropIndex(
                name: "ux_users_username_active",
                table: "users");
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX ux_users_username_active "
                + "ON users (LOWER(username)) WHERE deleted_at IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS ux_users_username_active;");
            migrationBuilder.CreateIndex(
                name: "ux_users_username_active",
                table: "users",
                column: "username",
                unique: true,
                filter: "deleted_at IS NULL");
        }
    }
}
