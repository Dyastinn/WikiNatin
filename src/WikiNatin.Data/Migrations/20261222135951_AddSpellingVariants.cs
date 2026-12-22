using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSpellingVariants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "spelling_variants",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    words = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_spelling_variants", x => x.id);
                });

            // Common Taglish short forms to start with. An Admin can change them in Settings, Search.
            migrationBuilder.Sql(
                """
                INSERT INTO spelling_variants (words) VALUES
                    ('{hindi,di,d}'),
                    ('{yung,iyong,ung}'),
                    ('{ako,aq}'),
                    ('{kasi,kse,kc}'),
                    ('{lang,lng}'),
                    ('{naman,nmn}'),
                    ('{pwede,puwede,pde}'),
                    ('{wala,wla}'),
                    ('{mayroon,meron}'),
                    ('{dito,d2}'),
                    ('{sino,cno}'),
                    ('{saan,san}'),
                    ('{siya,sya}'),
                    ('{kailan,kelan}'),
                    ('{kailangan,kelangan}'),
                    ('{bakit,bkt}'),
                    ('{salamat,slmt}'),
                    ('{paki,pki}'),
                    ('{please,pls,plz}'),
                    ('{password,pwd,pw}'),
                    ('{message,msg}'),
                    ('{number,nbr}'),
                    ('{document,doc}');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "spelling_variants");
        }
    }
}
