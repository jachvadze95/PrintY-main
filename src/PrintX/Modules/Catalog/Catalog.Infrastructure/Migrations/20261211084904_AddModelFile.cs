using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Catalog.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddModelFile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The generated AddColumn for "xmin" (the row-version concurrency token) was removed on purpose:
            // xmin is a PostgreSQL system column that every table already has, so it cannot be added.
            migrationBuilder.AddColumn<string>(
                name: "file_format",
                schema: "catalog",
                table: "models",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "file_name",
                schema: "catalog",
                table: "models",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "file_sha256",
                schema: "catalog",
                table: "models",
                type: "character(64)",
                fixedLength: true,
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "file_size_bytes",
                schema: "catalog",
                table: "models",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "file_storage_key",
                schema: "catalog",
                table: "models",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "file_uploaded_at",
                schema: "catalog",
                table: "models",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // No DropColumn for "xmin": it is a system column (see Up).
            migrationBuilder.DropColumn(
                name: "file_format",
                schema: "catalog",
                table: "models");

            migrationBuilder.DropColumn(
                name: "file_name",
                schema: "catalog",
                table: "models");

            migrationBuilder.DropColumn(
                name: "file_sha256",
                schema: "catalog",
                table: "models");

            migrationBuilder.DropColumn(
                name: "file_size_bytes",
                schema: "catalog",
                table: "models");

            migrationBuilder.DropColumn(
                name: "file_storage_key",
                schema: "catalog",
                table: "models");

            migrationBuilder.DropColumn(
                name: "file_uploaded_at",
                schema: "catalog",
                table: "models");
        }
    }
}
