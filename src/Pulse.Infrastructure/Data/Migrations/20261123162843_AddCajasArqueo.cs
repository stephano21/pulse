using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCajasArqueo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CajaSesionId",
                schema: "pulse",
                table: "ventas",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CajaSesionId",
                schema: "pulse",
                table: "pagos_proveedor",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CajaSesionId",
                schema: "pulse",
                table: "cobros",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MetodoPago",
                schema: "pulse",
                table: "cobros",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                // Los cobros anteriores a este cambio no guardaban el método: se asumen en efectivo.
                defaultValue: "Efectivo");

            migrationBuilder.CreateTable(
                name: "cajas",
                schema: "pulse",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    MontoAperturaSugerido = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Activa = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cajas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_cajas_tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "pulse",
                        principalTable: "tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "caja_sesiones",
                schema: "pulse",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CajaId = table.Column<Guid>(type: "uuid", nullable: false),
                    AbiertaPorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    AbiertaAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    MontoApertura = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    CerradaPorUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CerradaAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    MontoContado = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    MontoEsperado = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    Diferencia = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    NotaCierre = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_caja_sesiones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_caja_sesiones_cajas_CajaId",
                        column: x => x.CajaId,
                        principalSchema: "pulse",
                        principalTable: "cajas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_caja_sesiones_tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "pulse",
                        principalTable: "tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "caja_sesion_local_mappings",
                schema: "pulse",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    LocalId = table.Column<long>(type: "bigint", nullable: false),
                    CajaSesionId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_caja_sesion_local_mappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_caja_sesion_local_mappings_caja_sesiones_CajaSesionId",
                        column: x => x.CajaSesionId,
                        principalSchema: "pulse",
                        principalTable: "caja_sesiones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "movimientos_caja",
                schema: "pulse",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CajaSesionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Tipo = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Monto = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Concepto = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    Fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_movimientos_caja", x => x.Id);
                    table.ForeignKey(
                        name: "FK_movimientos_caja_caja_sesiones_CajaSesionId",
                        column: x => x.CajaSesionId,
                        principalSchema: "pulse",
                        principalTable: "caja_sesiones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_movimientos_caja_tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "pulse",
                        principalTable: "tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "movimiento_caja_local_mappings",
                schema: "pulse",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    LocalId = table.Column<long>(type: "bigint", nullable: false),
                    MovimientoId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_movimiento_caja_local_mappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_movimiento_caja_local_mappings_movimientos_caja_MovimientoId",
                        column: x => x.MovimientoId,
                        principalSchema: "pulse",
                        principalTable: "movimientos_caja",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ventas_CajaSesionId",
                schema: "pulse",
                table: "ventas",
                column: "CajaSesionId");

            migrationBuilder.CreateIndex(
                name: "IX_pagos_proveedor_CajaSesionId",
                schema: "pulse",
                table: "pagos_proveedor",
                column: "CajaSesionId");

            migrationBuilder.CreateIndex(
                name: "IX_cobros_CajaSesionId",
                schema: "pulse",
                table: "cobros",
                column: "CajaSesionId");

            migrationBuilder.CreateIndex(
                name: "IX_caja_sesion_local_mappings_CajaSesionId",
                schema: "pulse",
                table: "caja_sesion_local_mappings",
                column: "CajaSesionId");

            migrationBuilder.CreateIndex(
                name: "IX_caja_sesion_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "caja_sesion_local_mappings",
                columns: new[] { "TenantId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_caja_sesiones_CajaId_abierta",
                schema: "pulse",
                table: "caja_sesiones",
                column: "CajaId",
                unique: true,
                filter: "\"CerradaAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_caja_sesiones_CajaId_AbiertaAt",
                schema: "pulse",
                table: "caja_sesiones",
                columns: new[] { "CajaId", "AbiertaAt" });

            migrationBuilder.CreateIndex(
                name: "IX_caja_sesiones_TenantId_UpdatedAt",
                schema: "pulse",
                table: "caja_sesiones",
                columns: new[] { "TenantId", "UpdatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_cajas_TenantId_UpdatedAt",
                schema: "pulse",
                table: "cajas",
                columns: new[] { "TenantId", "UpdatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_movimiento_caja_local_mappings_MovimientoId",
                schema: "pulse",
                table: "movimiento_caja_local_mappings",
                column: "MovimientoId");

            migrationBuilder.CreateIndex(
                name: "IX_movimiento_caja_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "movimiento_caja_local_mappings",
                columns: new[] { "TenantId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_movimientos_caja_CajaSesionId",
                schema: "pulse",
                table: "movimientos_caja",
                column: "CajaSesionId");

            migrationBuilder.CreateIndex(
                name: "IX_movimientos_caja_TenantId_CreatedAt",
                schema: "pulse",
                table: "movimientos_caja",
                columns: new[] { "TenantId", "CreatedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_cobros_caja_sesiones_CajaSesionId",
                schema: "pulse",
                table: "cobros",
                column: "CajaSesionId",
                principalSchema: "pulse",
                principalTable: "caja_sesiones",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_pagos_proveedor_caja_sesiones_CajaSesionId",
                schema: "pulse",
                table: "pagos_proveedor",
                column: "CajaSesionId",
                principalSchema: "pulse",
                principalTable: "caja_sesiones",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ventas_caja_sesiones_CajaSesionId",
                schema: "pulse",
                table: "ventas",
                column: "CajaSesionId",
                principalSchema: "pulse",
                principalTable: "caja_sesiones",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_cobros_caja_sesiones_CajaSesionId",
                schema: "pulse",
                table: "cobros");

            migrationBuilder.DropForeignKey(
                name: "FK_pagos_proveedor_caja_sesiones_CajaSesionId",
                schema: "pulse",
                table: "pagos_proveedor");

            migrationBuilder.DropForeignKey(
                name: "FK_ventas_caja_sesiones_CajaSesionId",
                schema: "pulse",
                table: "ventas");

            migrationBuilder.DropTable(
                name: "caja_sesion_local_mappings",
                schema: "pulse");

            migrationBuilder.DropTable(
                name: "movimiento_caja_local_mappings",
                schema: "pulse");

            migrationBuilder.DropTable(
                name: "movimientos_caja",
                schema: "pulse");

            migrationBuilder.DropTable(
                name: "caja_sesiones",
                schema: "pulse");

            migrationBuilder.DropTable(
                name: "cajas",
                schema: "pulse");

            migrationBuilder.DropIndex(
                name: "IX_ventas_CajaSesionId",
                schema: "pulse",
                table: "ventas");

            migrationBuilder.DropIndex(
                name: "IX_pagos_proveedor_CajaSesionId",
                schema: "pulse",
                table: "pagos_proveedor");

            migrationBuilder.DropIndex(
                name: "IX_cobros_CajaSesionId",
                schema: "pulse",
                table: "cobros");

            migrationBuilder.DropColumn(
                name: "CajaSesionId",
                schema: "pulse",
                table: "ventas");

            migrationBuilder.DropColumn(
                name: "CajaSesionId",
                schema: "pulse",
                table: "pagos_proveedor");

            migrationBuilder.DropColumn(
                name: "CajaSesionId",
                schema: "pulse",
                table: "cobros");

            migrationBuilder.DropColumn(
                name: "MetodoPago",
                schema: "pulse",
                table: "cobros");
        }
    }
}
