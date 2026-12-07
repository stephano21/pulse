using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pulse.Domain;
using Pulse.Infrastructure.Admin;
using Pulse.Infrastructure.Data;
using Pulse.Infrastructure.Identity;

namespace Pulse.Tests;

/// <summary>
/// Gestión del equipo desde /v1/team (alta con nombre, edición de nombre/rol y la regla de "nunca
/// dejar el negocio sin Dueño activo"). Contra Postgres real, igual que CajaIntegrationTests
/// (variable PULSE_TEST_PG).
/// </summary>
[Trait("Category", "Integration")]
public sealed class TeamUsersIntegrationTests : IAsyncLifetime
{
    private ServiceProvider provider = null!;
    private PulseDbContext db = null!;
    private AdminService admin = null!;
    private readonly Guid tenantId = Guid.NewGuid();
    private readonly Guid otroTenantId = Guid.NewGuid();
    private const string Password = "Clave123!";

    public async Task InitializeAsync()
    {
        var baseCs = Environment.GetEnvironmentVariable("PULSE_TEST_PG")
            ?? throw new InvalidOperationException("Definí PULSE_TEST_PG para correr los tests de integración.");
        var cs = $"{baseCs};Database=pulse_test_{Guid.NewGuid():N}";

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<PulseDbContext>(o => o.UseNpgsql(cs));
        services.AddIdentityCore<ApplicationUser>(o => o.User.RequireUniqueEmail = true)
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<PulseDbContext>()
            .AddDefaultTokenProviders();
        provider = services.BuildServiceProvider();

        db = provider.GetRequiredService<PulseDbContext>();
        await db.Database.MigrateAsync();

        var roles = provider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var r in new[] { Roles.SuperAdmin, Roles.Dueno, Roles.Gerente, Roles.Vendedor })
            if (!await roles.RoleExistsAsync(r))
                await roles.CreateAsync(new IdentityRole<Guid>(r));

        db.Tenants.AddRange(
            new Tenant { Id = tenantId, Name = "Bodega", CreatedAt = DateTimeOffset.UtcNow },
            new Tenant { Id = otroTenantId, Name = "Otra", CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();

        admin = new AdminService(db, provider.GetRequiredService<UserManager<ApplicationUser>>(), null!);
    }

    public async Task DisposeAsync()
    {
        await db.Database.EnsureDeletedAsync();
        await provider.DisposeAsync();
    }

    [Fact]
    public async Task Alta_guarda_el_nombre_y_aparece_en_la_lista()
    {
        var creado = await admin.CreateTeamUserAsync(tenantId, "juan@bodega.com", Password, Roles.Vendedor, "  Juan Pérez ", default);

        Assert.Equal("Juan Pérez", creado.FullName);
        var lista = await admin.ListUsersAsync(tenantId, default);
        var juan = Assert.Single(lista);
        Assert.Equal("Juan Pérez", juan.FullName);
        Assert.Equal([Roles.Vendedor], juan.Roles);
    }

    [Fact]
    public async Task Editar_cambia_nombre_y_rol_y_nombre_vacio_lo_borra()
    {
        await admin.CreateTeamUserAsync(tenantId, "duena@bodega.com", Password, Roles.Dueno, "Dueña", default);
        var vendedor = await admin.CreateTeamUserAsync(tenantId, "ana@bodega.com", Password, Roles.Vendedor, "Ana", default);

        var editado = await admin.UpdateTeamUserAsync(tenantId, vendedor.Id, "Ana López", Roles.Gerente, default);
        Assert.NotNull(editado);
        Assert.Equal("Ana López", editado.FullName);
        Assert.Equal([Roles.Gerente], editado.Roles);

        var sinNombre = await admin.UpdateTeamUserAsync(tenantId, vendedor.Id, "", null, default);
        Assert.Null(sinNombre!.FullName);
        Assert.Equal([Roles.Gerente], sinNombre.Roles); // role null = no tocar
    }

    [Fact]
    public async Task No_se_puede_degradar_ni_desactivar_al_unico_Dueno_activo()
    {
        var duena = await admin.CreateTeamUserAsync(tenantId, "duena@bodega.com", Password, Roles.Dueno, null, default);

        await Assert.ThrowsAsync<InvalidOperationException>(() => admin.UpdateTeamUserAsync(tenantId, duena.Id, null, Roles.Vendedor, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => admin.SetTeamUserActiveAsync(tenantId, duena.Id, false, default));

        // Con un segundo Dueño activo ya se puede.
        var socio = await admin.CreateTeamUserAsync(tenantId, "socio@bodega.com", Password, Roles.Dueno, null, default);
        Assert.True(await admin.SetTeamUserActiveAsync(tenantId, duena.Id, false, default));

        // …pero el socio pasa a ser el único Dueño activo (la otra está desactivada).
        await Assert.ThrowsAsync<InvalidOperationException>(() => admin.UpdateTeamUserAsync(tenantId, socio.Id, null, Roles.Gerente, default));
    }

    [Fact]
    public async Task Un_Dueno_de_otro_tenant_no_cuenta_ni_puede_editar()
    {
        var duena = await admin.CreateTeamUserAsync(tenantId, "duena@bodega.com", Password, Roles.Dueno, null, default);
        await admin.CreateTeamUserAsync(otroTenantId, "otro@otra.com", Password, Roles.Dueno, null, default);

        await Assert.ThrowsAsync<InvalidOperationException>(() => admin.SetTeamUserActiveAsync(tenantId, duena.Id, false, default));
        Assert.Null(await admin.UpdateTeamUserAsync(otroTenantId, duena.Id, "Hack", Roles.Vendedor, default));
    }
}
