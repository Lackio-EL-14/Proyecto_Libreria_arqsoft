using Libreria.Servicio.Proveedores.Application.Models;
using Libreria.Servicio.Proveedores.Application.Ports.Secondary;
using Libreria.Servicio.Proveedores.Application.Services;
using Libreria.Servicio.Proveedores.Application.Validators;
using Libreria.Servicio.Proveedores.Domain;

namespace Libreria.Servicio.Proveedores.Tests.Aplicacion;

public sealed class ProveedorServiceTests
{
    private readonly RepositorioProveedoresEnMemoria _repositorio = new();
    private readonly FakeCurrentUser _usuarioActual = new();

    private ProveedorService Servicio()
    {
        var fabrica = new FabricaEnMemoria(_repositorio);
        return new ProveedorService(fabrica, new ProveedorValidator(fabrica), _usuarioActual);
    }

    [Fact]
    public async Task Registrar_normalizes_all_fields_including_cargo_and_records_int_audit()
    {
        var input = ProveedorValidatorTests.Valido();
        input.RazonSocial = "  Juan\t  Pérez   SRL  ";
        input.NombreContacto = "  Juan   Pérez  ";
        input.CargoContacto = "  Gerente\t\u00A0  Comercial  ";

        var resultado = await Servicio().RegistrarAsync(input);

        Assert.True(resultado.IsSuccess);
        Assert.True(resultado.Valor!.Id > 0);
        Assert.Equal("Juan Pérez SRL", resultado.Valor.RazonSocial);
        Assert.Equal("Juan Pérez", resultado.Valor.NombreContacto);
        Assert.Equal("Gerente Comercial", resultado.Valor.CargoContacto);
        Assert.Equal(RepositorioProveedoresEnMemoria.UsuarioPrueba, resultado.Valor.UsuarioCreacionId);
        var guardado = Assert.Single(_repositorio.Proveedores);
        Assert.True(guardado.ContactoPrincipal!.EsPrincipal);
        Assert.Equal(RepositorioProveedoresEnMemoria.UsuarioPrueba, guardado.ContactoPrincipal.UsuarioCreacionId);
    }

    [Fact]
    public async Task Register_fails_validation_when_current_user_is_missing()
    {
        _usuarioActual.UsuarioId = null;

        var resultado = await Servicio().RegistrarAsync(ProveedorValidatorTests.Valido());

        Assert.Equal(TipoError.Validacion, resultado.Tipo);
        Assert.Equal(ProveedorService.MensajeUsuarioNoIdentificado, resultado.Errores[nameof(IUsuarioActual.UsuarioId)]);
        Assert.Empty(_repositorio.Proveedores);
    }

    [Fact]
    public async Task Registrar_con_datos_invalidos_no_guarda_nada()
    {
        var resultado = await Servicio().RegistrarAsync(new ProveedorInput());

        Assert.Equal(TipoError.Validacion, resultado.Tipo);
        Assert.Empty(_repositorio.Proveedores);
    }

    [Fact]
    public async Task Duplicado_detectado_por_la_base_se_traduce_a_conflicto()
    {
        _repositorio.LanzarDuplicadoAlGuardar = true;

        var resultado = await Servicio().RegistrarAsync(ProveedorValidatorTests.Valido());

        Assert.Equal(TipoError.Conflicto, resultado.Tipo);
        Assert.Equal(ProveedorValidator.MensajeNitDuplicado, Assert.Single(resultado.Errors()));
    }

    [Fact]
    public async Task Actualizar_un_proveedor_inexistente_es_no_encontrado()
    {
        var resultado = await Servicio().ActualizarAsync(999, ProveedorValidatorTests.Valido());

        Assert.Equal(TipoError.NoEncontrado, resultado.Tipo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    public async Task Operations_with_non_positive_id_return_validation_error(int invalidId)
    {
        var servicio = Servicio();

        var getResult = await servicio.ObtenerAsync(invalidId);
        var updateResult = await servicio.ActualizarAsync(invalidId, ProveedorValidatorTests.Valido());
        var statusResult = await servicio.CambiarEstadoAsync(invalidId, false);

        Assert.Equal(TipoError.Validacion, getResult.Tipo);
        Assert.Equal(ProveedorService.MensajeIdInvalido, getResult.Errores["id"]);
        Assert.Equal(TipoError.Validacion, updateResult.Tipo);
        Assert.Equal(TipoError.Validacion, statusResult.Tipo);
    }

    [Fact]
    public async Task Update_and_status_change_fail_validation_when_current_user_is_missing()
    {
        _repositorio.Proveedores.Add(new Proveedor { ProveedorId = 1, Nit = "1023456019", Estado = true });
        _usuarioActual.UsuarioId = 0;
        var servicio = Servicio();

        var updateResult = await servicio.ActualizarAsync(1, ProveedorValidatorTests.Valido());
        var statusResult = await servicio.CambiarEstadoAsync(1, false);

        Assert.Equal(TipoError.Validacion, updateResult.Tipo);
        Assert.Equal(TipoError.Validacion, statusResult.Tipo);
    }

    [Fact]
    public async Task Actualizar_un_proveedor_inactivo_es_conflicto()
    {
        _repositorio.Proveedores.Add(new Proveedor { ProveedorId = 1, Nit = "1023456019", Estado = false });

        var resultado = await Servicio().ActualizarAsync(1, ProveedorValidatorTests.Valido());

        Assert.Equal(TipoError.Conflicto, resultado.Tipo);
        Assert.Equal("El proveedor está inactivo. Reactívelo antes de editarlo.", Assert.Single(resultado.Errors()));
    }

    [Fact]
    public async Task Actualizar_applies_changes_and_normalizes_cargo_contacto()
    {
        _repositorio.Proveedores.Add(new Proveedor { ProveedorId = 1, Nit = "1023456019", RazonSocial = "Antigua", UsuarioCreacionId = 1 });
        var input = ProveedorValidatorTests.Valido();
        input.RazonSocial = "  Distribuidora\t  Andina   SRL  ";
        input.CargoContacto = "  Jefe\t  de   Pedidos  ";

        var resultado = await Servicio().ActualizarAsync(1, input);

        Assert.True(resultado.IsSuccess);
        Assert.Equal("Distribuidora Andina SRL", resultado.Valor!.RazonSocial);
        Assert.Equal("Jefe de Pedidos", resultado.Valor.CargoContacto);
        Assert.Equal(RepositorioProveedoresEnMemoria.UsuarioPrueba, resultado.Valor.UsuarioModificacionId);
    }

    [Fact]
    public async Task Baja_logica_y_reactivacion()
    {
        _repositorio.Proveedores.Add(new Proveedor { ProveedorId = 1, Nit = "1", Estado = true });
        var servicio = Servicio();

        Assert.True((await servicio.CambiarEstadoAsync(1, false)).IsSuccess);
        Assert.False(_repositorio.Proveedores[0].Estado);
        Assert.Equal(TipoError.NoEncontrado, (await servicio.CambiarEstadoAsync(1, false)).Tipo);
        Assert.True((await servicio.CambiarEstadoAsync(1, true)).IsSuccess);
    }

    [Fact]
    public async Task Listar_filtra_por_estado()
    {
        _repositorio.Proveedores.Add(new Proveedor { ProveedorId = 1, RazonSocial = "Activo", Estado = true });
        _repositorio.Proveedores.Add(new Proveedor { ProveedorId = 2, RazonSocial = "Inactivo", Estado = false });

        var activos = await Servicio().ListarAsync(new FiltroProveedores());

        Assert.Equal("Activo", Assert.Single(activos).RazonSocial);
    }
}
