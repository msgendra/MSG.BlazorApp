using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MSG.BlazorApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MakePostSeoUrlIndexPartial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Posts_SeoUrl",
                table: "Posts");

            migrationBuilder.CreateIndex(
                name: "IX_Posts_SeoUrl",
                table: "Posts",
                column: "SeoUrl",
                unique: true,
                filter: "\"IsDeleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Posts_SeoUrl",
                table: "Posts");

            migrationBuilder.CreateIndex(
                name: "IX_Posts_SeoUrl",
                table: "Posts",
                column: "SeoUrl",
                unique: true);
        }
    }
}
