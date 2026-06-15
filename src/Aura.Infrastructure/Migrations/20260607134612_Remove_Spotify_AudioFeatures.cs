using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Aura.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Remove_Spotify_AudioFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AvgDanceability",
                table: "SpotifySnapshots");

            migrationBuilder.DropColumn(
                name: "AvgEnergy",
                table: "SpotifySnapshots");

            migrationBuilder.DropColumn(
                name: "AvgValence",
                table: "SpotifySnapshots");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AvgDanceability",
                table: "SpotifySnapshots",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AvgEnergy",
                table: "SpotifySnapshots",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AvgValence",
                table: "SpotifySnapshots",
                type: "numeric",
                nullable: true);
        }
    }
}
