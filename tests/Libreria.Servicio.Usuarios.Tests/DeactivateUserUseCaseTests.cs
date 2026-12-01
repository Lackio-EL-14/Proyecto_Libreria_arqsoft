using Libreria.Servicio.Usuarios.Application.DTOs.Users;
using Libreria.Servicio.Usuarios.Application.UseCases.Users;
using Libreria.Servicio.Usuarios.Domain.Constants;
using Libreria.Servicio.Usuarios.Infrastructure.Identidad;
using Libreria.Servicio.Usuarios.Tests.TestDoubles;

namespace Libreria.Servicio.Usuarios.Tests;

public sealed class DeactivateUserUseCaseTests
{
    [Fact]
    public async Task ActiveAdministrator_DeactivatesUser()
    {
        var targetKeycloakId = Guid.NewGuid();

        var repository = new FakeUserRepository();
        repository.UsersForDeactivation.Add(
            User(
                1,
                Guid.NewGuid(),
                UserStatuses.Active,
                SystemRoles.Administrator));

        repository.UsersForDeactivation.Add(
            User(
                2,
                targetKeycloakId,
                UserStatuses.Active,
                "Vendedor"));

        var currentUser = new FakeCurrentUser
        {
            UserId = repository.UsersForDeactivation[0].UserId,
            Username = "admin"
        };

        var transactionRunner = new FakeTransactionRunner();

        var useCase = new DeactivateUserUseCase(
            repository,
            currentUser,
            transactionRunner,
            new ProveedorIdentidadEnMemoria());

        var result =
            await useCase.ExecuteAsync(2);

        Assert.Equal(
            DeactivateUserResult.Success,
            result);

        Assert.Equal(2, repository.DeactivatedUserId);
        Assert.Equal(1, repository.DeactivatedByUserId);
        Assert.True(transactionRunner.SerializableExecuted);
    }

    [Fact]
    public async Task NonAdministrator_CannotDeactivateUser()
    {
        var targetKeycloakId = Guid.NewGuid();

        var repository = new FakeUserRepository();

        repository.UsersForDeactivation.Add(
            User(
                2,
                Guid.NewGuid(),
                UserStatuses.Active,
                "Vendedor"));

        repository.UsersForDeactivation.Add(
            User(
                3,
                targetKeycloakId,
                UserStatuses.Active,
                "Vendedor"));

        var useCase = CreateUseCase(
            repository,
            currentUserId: 2);

        var result =
            await useCase.ExecuteAsync(3);

        Assert.Equal(
            DeactivateUserResult.ActorNotAuthorized,
            result);

        Assert.Null(repository.DeactivatedUserId);
    }

    [Fact]
    public async Task MissingUser_ReturnsNotFound()
    {
        var repository = new FakeUserRepository();

        repository.UsersForDeactivation.Add(
            User(
                1,
                Guid.NewGuid(),
                UserStatuses.Active,
                SystemRoles.Administrator));

        var useCase = CreateUseCase(
            repository,
            currentUserId: 1);

        var result =
            await useCase.ExecuteAsync(99);

        Assert.Equal(
            DeactivateUserResult.NotFound,
            result);

        Assert.Null(repository.DeactivatedUserId);
    }

    [Fact]
    public async Task AlreadyInactiveUser_CannotBeDeactivated()
    {
        var targetKeycloakId = Guid.NewGuid();

        var repository = new FakeUserRepository();

        repository.UsersForDeactivation.Add(
            User(
                1,
                Guid.NewGuid(),
                UserStatuses.Active,
                SystemRoles.Administrator));

        repository.UsersForDeactivation.Add(
            User(
                2,
                targetKeycloakId,
                UserStatuses.Inactive,
                "Vendedor"));

        var useCase = CreateUseCase(
            repository,
            currentUserId: 1);

        var result =
            await useCase.ExecuteAsync(2);

        Assert.Equal(
            DeactivateUserResult.AlreadyInactive,
            result);

        Assert.Null(repository.DeactivatedUserId);
    }

    [Fact]
    public async Task Administrator_CannotDeactivateSelf()
    {
        var actorKeycloakId = Guid.NewGuid();

        var repository = new FakeUserRepository();

        repository.UsersForDeactivation.Add(
            User(
                1,
                actorKeycloakId,
                UserStatuses.Active,
                SystemRoles.Administrator));

        repository.UsersForDeactivation.Add(
            User(
                2,
                Guid.NewGuid(),
                UserStatuses.Active,
                SystemRoles.Administrator));

        var useCase = CreateUseCase(
            repository,
            currentUserId: 1);

        var result =
            await useCase.ExecuteAsync(1);

        Assert.Equal(
            DeactivateUserResult.SelfDeactivation,
            result);

        Assert.Null(repository.DeactivatedUserId);
    }

    [Fact]
    public async Task LastActiveAdministrator_CannotBeDeactivated()
    {
        var actorKeycloakId = Guid.NewGuid();

        var repository = new FakeUserRepository();

        repository.UsersForDeactivation.Add(
            User(
                1,
                actorKeycloakId,
                UserStatuses.Active,
                SystemRoles.Administrator));

        repository.UsersForDeactivation.Add(
            User(
                2,
                Guid.NewGuid(),
                UserStatuses.Active,
                "Vendedor"));

        var useCase = CreateUseCase(
            repository,
            currentUserId: 1);

        var result =
            await useCase.ExecuteAsync(1);

        Assert.Equal(
            DeactivateUserResult.LastActiveAdministrator,
            result);

        Assert.Null(repository.DeactivatedUserId);
    }

    [Fact]
    public async Task Baja_DeshabilitaAlUsuarioEnKeycloak()
    {
        var identidad = new ProveedorIdentidadEnMemoria();
        var vendedor = ProveedorIdentidadEnMemoria.IdVendedorSemilla;
        var repository = new FakeUserRepository();
        repository.UsersForDeactivation.Add(User(1, Guid.NewGuid(), UserStatuses.Active, SystemRoles.Administrator));
        repository.UsersForDeactivation.Add(User(2, vendedor, UserStatuses.Active, "Vendedor"));

        var result = await CreateUseCase(repository, currentUserId: 1, identidad).ExecuteAsync(2);

        Assert.Equal(DeactivateUserResult.Success, result);
        Assert.False(identidad.Usuarios[vendedor].Habilitado);
    }

    [Fact]
    public async Task KeycloakCaido_DevuelveNoDisponible()
    {
        var identidad = new ProveedorIdentidadEnMemoria
        {
            FallarSiguienteLlamada = new HttpRequestException("Keycloak caído")
        };
        var target = Guid.NewGuid();
        var repository = new FakeUserRepository();
        repository.UsersForDeactivation.Add(User(1, Guid.NewGuid(), UserStatuses.Active, SystemRoles.Administrator));
        repository.UsersForDeactivation.Add(User(2, target, UserStatuses.Active, "Vendedor"));

        var result = await CreateUseCase(repository, currentUserId: 1, identidad).ExecuteAsync(2);

        Assert.Equal(DeactivateUserResult.IdentityProviderUnavailable, result);
    }

    [Fact]
    public async Task UsuarioSinCuentaEnKeycloak_SeDaDeBajaSoloEnLaBd()
    {
        var identidad = new ProveedorIdentidadEnMemoria { FallarSiguienteLlamada = new HttpRequestException("no debería llamarse") };
        var target = Guid.NewGuid();
        var repository = new FakeUserRepository();
        repository.UsersForDeactivation.Add(User(1, Guid.NewGuid(), UserStatuses.Active, SystemRoles.Administrator));
        repository.UsersForDeactivation.Add(User(2, target, UserStatuses.Active, "Vendedor", sinKeycloak: true));

        var result = await CreateUseCase(repository, currentUserId: 1, identidad).ExecuteAsync(2);

        Assert.Equal(DeactivateUserResult.Success, result);
        Assert.Equal(2, repository.DeactivatedUserId);
    }

    [Fact]
    public async Task ElActorSeIdentificaPorSuIdPuro_NoPorSuSub()
    {
        var repository = new FakeUserRepository();
        repository.UsersForDeactivation.Add(User(1, Guid.NewGuid(), UserStatuses.Active, SystemRoles.Administrator));
        repository.UsersForDeactivation.Add(User(2, Guid.NewGuid(), UserStatuses.Active, "Vendedor"));

        // El sub del token no coincide con ningún KeycloakId: solo cuenta el usuario_id.
        var useCase = new DeactivateUserUseCase(
            repository,
            new FakeCurrentUser { UserId = 1, KeycloakId = Guid.NewGuid(), Username = "admin" },
            new FakeTransactionRunner(),
            new ProveedorIdentidadEnMemoria());

        Assert.Equal(DeactivateUserResult.Success, await useCase.ExecuteAsync(2));
        Assert.Equal(1, repository.DeactivatedByUserId);
    }

    private static DeactivateUserUseCase CreateUseCase(
        FakeUserRepository repository,
        int currentUserId,
        ProveedorIdentidadEnMemoria? identidad = null)
    {
        return new DeactivateUserUseCase(
            repository,
            new FakeCurrentUser
            {
                UserId = currentUserId,
                Username = "usuario-prueba"
            },
            new FakeTransactionRunner(),
            identidad ?? new ProveedorIdentidadEnMemoria());
    }

    private static UserDeactivationData User(
        int userId,
        Guid keycloakId,
        string status,
        string role,
        bool roleActive = true,
        bool sinKeycloak = false)
    {
        return new UserDeactivationData(
            userId,
            sinKeycloak ? null : keycloakId,
            status,
            role,
            roleActive);
    }
}