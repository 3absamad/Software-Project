using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PayLink.Data.Migrations
{
    /// <inheritdoc />
    public partial class ProtectAuditLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Role",
                table: "audit_logs",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.Sql("CREATE ROLE [PayLinkAuditWriter] AUTHORIZATION [dbo];");
            migrationBuilder.Sql("GRANT SELECT, INSERT ON OBJECT::[dbo].[audit_logs] TO [PayLinkAuditWriter]; DENY UPDATE, DELETE ON OBJECT::[dbo].[audit_logs] TO [PayLinkAuditWriter];");
            migrationBuilder.Sql("EXEC(N'CREATE TRIGGER [dbo].[TR_AuditLog_AppendOnly] ON [dbo].[audit_logs] INSTEAD OF UPDATE, DELETE AS BEGIN SET NOCOUNT ON; THROW 51025, ''Audit log is append only.'', 1; END');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [dbo].[TR_AuditLog_AppendOnly];");
            migrationBuilder.Sql("DROP ROLE [PayLinkAuditWriter];");

            migrationBuilder.DropColumn(
                name: "Role",
                table: "audit_logs");
        }
    }
}
