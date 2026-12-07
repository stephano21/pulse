using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSyncDeviceIdToLocalMappings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_venta_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "venta_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_unidad_medida_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "unidad_medida_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_proveedor_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "proveedor_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_product_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "product_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_pago_proveedor_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "pago_proveedor_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_movimiento_caja_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "movimiento_caja_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_compra_proveedor_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "compra_proveedor_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_cobro_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "cobro_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_cliente_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "cliente_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_caja_sesion_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "caja_sesion_local_mappings");

            migrationBuilder.AddColumn<string>(
                name: "DeviceId",
                schema: "pulse",
                table: "venta_local_mappings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DeviceId",
                schema: "pulse",
                table: "unidad_medida_local_mappings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DeviceId",
                schema: "pulse",
                table: "proveedor_local_mappings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DeviceId",
                schema: "pulse",
                table: "product_local_mappings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DeviceId",
                schema: "pulse",
                table: "pago_proveedor_local_mappings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DeviceId",
                schema: "pulse",
                table: "movimiento_caja_local_mappings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DeviceId",
                schema: "pulse",
                table: "compra_proveedor_local_mappings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DeviceId",
                schema: "pulse",
                table: "cobro_local_mappings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DeviceId",
                schema: "pulse",
                table: "cliente_local_mappings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DeviceId",
                schema: "pulse",
                table: "caja_sesion_local_mappings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_venta_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "venta_local_mappings",
                columns: new[] { "TenantId", "DeviceId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_unidad_medida_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "unidad_medida_local_mappings",
                columns: new[] { "TenantId", "DeviceId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_proveedor_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "proveedor_local_mappings",
                columns: new[] { "TenantId", "DeviceId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_product_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "product_local_mappings",
                columns: new[] { "TenantId", "DeviceId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_pago_proveedor_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "pago_proveedor_local_mappings",
                columns: new[] { "TenantId", "DeviceId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_movimiento_caja_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "movimiento_caja_local_mappings",
                columns: new[] { "TenantId", "DeviceId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_compra_proveedor_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "compra_proveedor_local_mappings",
                columns: new[] { "TenantId", "DeviceId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cobro_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "cobro_local_mappings",
                columns: new[] { "TenantId", "DeviceId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cliente_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "cliente_local_mappings",
                columns: new[] { "TenantId", "DeviceId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_caja_sesion_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "caja_sesion_local_mappings",
                columns: new[] { "TenantId", "DeviceId", "LocalId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_venta_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "venta_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_unidad_medida_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "unidad_medida_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_proveedor_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "proveedor_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_product_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "product_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_pago_proveedor_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "pago_proveedor_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_movimiento_caja_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "movimiento_caja_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_compra_proveedor_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "compra_proveedor_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_cobro_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "cobro_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_cliente_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "cliente_local_mappings");

            migrationBuilder.DropIndex(
                name: "IX_caja_sesion_local_mappings_TenantId_DeviceId_LocalId",
                schema: "pulse",
                table: "caja_sesion_local_mappings");

            migrationBuilder.DropColumn(
                name: "DeviceId",
                schema: "pulse",
                table: "venta_local_mappings");

            migrationBuilder.DropColumn(
                name: "DeviceId",
                schema: "pulse",
                table: "unidad_medida_local_mappings");

            migrationBuilder.DropColumn(
                name: "DeviceId",
                schema: "pulse",
                table: "proveedor_local_mappings");

            migrationBuilder.DropColumn(
                name: "DeviceId",
                schema: "pulse",
                table: "product_local_mappings");

            migrationBuilder.DropColumn(
                name: "DeviceId",
                schema: "pulse",
                table: "pago_proveedor_local_mappings");

            migrationBuilder.DropColumn(
                name: "DeviceId",
                schema: "pulse",
                table: "movimiento_caja_local_mappings");

            migrationBuilder.DropColumn(
                name: "DeviceId",
                schema: "pulse",
                table: "compra_proveedor_local_mappings");

            migrationBuilder.DropColumn(
                name: "DeviceId",
                schema: "pulse",
                table: "cobro_local_mappings");

            migrationBuilder.DropColumn(
                name: "DeviceId",
                schema: "pulse",
                table: "cliente_local_mappings");

            migrationBuilder.DropColumn(
                name: "DeviceId",
                schema: "pulse",
                table: "caja_sesion_local_mappings");

            migrationBuilder.CreateIndex(
                name: "IX_venta_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "venta_local_mappings",
                columns: new[] { "TenantId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_unidad_medida_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "unidad_medida_local_mappings",
                columns: new[] { "TenantId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_proveedor_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "proveedor_local_mappings",
                columns: new[] { "TenantId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_product_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "product_local_mappings",
                columns: new[] { "TenantId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_pago_proveedor_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "pago_proveedor_local_mappings",
                columns: new[] { "TenantId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_movimiento_caja_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "movimiento_caja_local_mappings",
                columns: new[] { "TenantId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_compra_proveedor_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "compra_proveedor_local_mappings",
                columns: new[] { "TenantId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cobro_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "cobro_local_mappings",
                columns: new[] { "TenantId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cliente_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "cliente_local_mappings",
                columns: new[] { "TenantId", "LocalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_caja_sesion_local_mappings_TenantId_LocalId",
                schema: "pulse",
                table: "caja_sesion_local_mappings",
                columns: new[] { "TenantId", "LocalId" },
                unique: true);
        }
    }
}
