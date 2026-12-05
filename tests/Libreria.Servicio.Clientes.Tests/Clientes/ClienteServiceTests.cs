using Libreria.Servicio.Clientes.Application.Models;
using Libreria.Servicio.Clientes.Application.Ports.Secondary;
using Libreria.Servicio.Clientes.Application.Services;
using Libreria.Servicio.Clientes.Application.Validators;
using Libreria.Servicio.Clientes.Domain;
using Libreria.Servicio.Clientes.Tests.Fakes;

namespace Libreria.Servicio.Clientes.Tests.Clientes;

public class ClienteServiceTests
{
    private readonly ClienteRepositoryFalso _repositorio = new();
    private readonly ClienteRepositoryFactoryFalsa _fabrica;
    private readonly FakeCurrentUser _usuarioActual = new();
    private readonly ClienteService _servicio;

    public ClienteServiceTests()
    {
        _fabrica = new ClienteRepositoryFactoryFalsa(_repositorio);
        _servicio = new ClienteService(_fabrica, new ClienteValidator(_fabrica), _usuarioActual);
    }

    [Fact]
    public void El_servicio_obtiene_su_repositorio_de_la_fabrica()
    {
        Assert.True(_fabrica.VecesUsada >= 1);
    }

    [Fact]
    public async Task Registrar_datos_validos_crea_el_cliente_activo_con_auditoria()
    {
        var resultado = await _servicio.RegistrarAsync(Input("  9876543 ", "  Juan\t  Pérez  ", "  ana@correo.bo  "));

        Assert.True(resultado.EsExito);
        var cliente = resultado.Valor!;
        Assert.True(cliente.Id > 0);
        Assert.Equal("9876543", cliente.CiNit);
        Assert.Equal("Juan Pérez", cliente.RazonSocial);
        Assert.Equal("ana@correo.bo", cliente.Correo);
        Assert.True(cliente.Estado);
        Assert.Equal(ClienteRepositoryFalso.UsuarioPrueba, cliente.UsuarioCreacionId);
        Assert.Single(_repositorio.Clientes);
    }

    [Fact]
    public async Task Register_fails_validation_when_current_user_is_missing()
    {
        _usuarioActual.UsuarioId = null;

        var resultado = await _servicio.RegistrarAsync(Input("9876543", "Juan Pérez"));

        Assert.Equal(TipoError.Validacion, resultado.Tipo);
        Assert.Equal(ClienteService.MensajeUsuarioNoIdentificado, resultado.Errores[nameof(IUsuarioActual.UsuarioId)]);
        Assert.Empty(_repositorio.Clientes);
    }

    [Fact]
    public async Task Registrar_sin_ci_nit_es_validacion_y_no_guarda()
    {
        var resultado = await _servicio.RegistrarAsync(Input("  ", "Ana"));

        Assert.Equal(TipoError.Validacion, resultado.Tipo);
        Assert.True(resultado.Errores.ContainsKey("CiNit"));
        Assert.Empty(_repositorio.Clientes);
    }

    [Fact]
    public async Task Registrar_ci_nit_existente_es_conflicto()
    {
        _repositorio.Agregar("9876543", "Otro");

        var resultado = await _servicio.RegistrarAsync(Input("9876543", "Ana"));

        Assert.Equal(TipoError.Conflicto, resultado.Tipo);
        Assert.Equal(ClienteValidator.MensajeCiNitDuplicado, resultado.Errores["CiNit"]);
        Assert.Single(_repositorio.Clientes);
    }

    [Fact]
    public async Task Registrar_cuando_la_bd_rechaza_el_duplicado_es_conflicto()
    {
        _repositorio.SimularDuplicadoEnEscritura = true;

        var resultado = await _servicio.RegistrarAsync(Input("9876543", "Ana"));

        Assert.Equal(TipoError.Conflicto, resultado.Tipo);
        Assert.Equal(ClienteValidator.MensajeCiNitDuplicado, resultado.Errores["CiNit"]);
    }

    [Fact]
    public async Task Actualizar_normalizes_whitespace_and_records_modifier()
    {
        var cliente = _repositorio.Agregar("111", "Ana");

        var resultado = await _servicio.ActualizarAsync(
            cliente.ClienteId,
            Input("  222  ", "  Juan\t  Pérez  ", "  ana@correo.bo "));

        Assert.True(resultado.EsExito);
        Assert.Equal("222", resultado.Valor!.CiNit);
        Assert.Equal("Juan Pérez", resultado.Valor.RazonSocial);
        Assert.Equal("ana@correo.bo", resultado.Valor.Correo);
        Assert.Equal(ClienteRepositoryFalso.UsuarioPrueba, resultado.Valor.UsuarioModificacionId);
    }

    [Fact]
    public async Task Actualizar_manteniendo_su_propio_ci_nit_es_exito()
    {
        var cliente = _repositorio.Agregar("111", "Ana");

        var resultado = await _servicio.ActualizarAsync(cliente.ClienteId, Input("111", "Ana María"));

        Assert.True(resultado.EsExito);
    }

    [Fact]
    public async Task Actualizar_con_el_ci_nit_de_otro_es_conflicto()
    {
        _repositorio.Agregar("111", "Ana");
        var otro = _repositorio.Agregar("222", "Luis");

        var resultado = await _servicio.ActualizarAsync(otro.ClienteId, Input("111", "Luis"));

        Assert.Equal(TipoError.Conflicto, resultado.Tipo);
        Assert.Equal("222", _repositorio.Clientes.Single(c => c.ClienteId == otro.ClienteId).CiNit);
    }

    [Fact]
    public async Task Actualizar_inexistente_es_no_encontrado()
    {
        var resultado = await _servicio.ActualizarAsync(999, Input("111", "Ana"));

        Assert.Equal(TipoError.NoEncontrado, resultado.Tipo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Operations_with_non_positive_id_return_validation_error(int invalidId)
    {
        var getResult = await _servicio.ObtenerAsync(invalidId);
        var updateResult = await _servicio.ActualizarAsync(invalidId, Input("111", "Ana"));
        var statusResult = await _servicio.CambiarEstadoAsync(invalidId, activo: false);

        Assert.Equal(TipoError.Validacion, getResult.Tipo);
        Assert.Equal(ClienteService.MensajeIdInvalido, getResult.Errores["id"]);
        Assert.Equal(TipoError.Validacion, updateResult.Tipo);
        Assert.Equal(TipoError.Validacion, statusResult.Tipo);
    }

    [Fact]
    public async Task Update_and_status_change_fail_validation_when_current_user_is_missing()
    {
        var cliente = _repositorio.Agregar("111", "Ana");
        _usuarioActual.UsuarioId = 0;

        var updateResult = await _servicio.ActualizarAsync(cliente.ClienteId, Input("111", "Ana María"));
        var statusResult = await _servicio.CambiarEstadoAsync(cliente.ClienteId, activo: false);

        Assert.Equal(TipoError.Validacion, updateResult.Tipo);
        Assert.Equal(TipoError.Validacion, statusResult.Tipo);
    }

    [Fact]
    public async Task Actualizar_un_inactivo_es_conflicto()
    {
        var cliente = _repositorio.Agregar("111", "Ana", estado: false);

        var resultado = await _servicio.ActualizarAsync(cliente.ClienteId, Input("111", "Ana María"));

        Assert.Equal(TipoError.Conflicto, resultado.Tipo);
        Assert.Equal(ClienteService.MensajeInactivo, resultado.Errores[string.Empty]);
    }

    [Fact]
    public async Task Actualizar_con_datos_invalidos_es_validacion()
    {
        var cliente = _repositorio.Agregar("111", "Ana");

        var resultado = await _servicio.ActualizarAsync(cliente.ClienteId, Input("111", "Ana", "no-es-correo"));

        Assert.Equal(TipoError.Validacion, resultado.Tipo);
        Assert.True(resultado.Errores.ContainsKey("Correo"));
    }

    [Fact]
    public async Task Cambiar_estado_da_de_baja_y_reactiva_sin_borrar()
    {
        var cliente = _repositorio.Agregar("111", "Ana");

        var baja = await _servicio.CambiarEstadoAsync(cliente.ClienteId, activo: false);
        Assert.True(baja.EsExito);
        Assert.False(_repositorio.Clientes.Single().Estado);

        var alta = await _servicio.CambiarEstadoAsync(cliente.ClienteId, activo: true);
        Assert.True(alta.EsExito);
        Assert.True(_repositorio.Clientes.Single().Estado);
    }

    [Fact]
    public async Task Cambiar_estado_de_inexistente_es_no_encontrado()
    {
        var resultado = await _servicio.CambiarEstadoAsync(999, activo: false);

        Assert.Equal(TipoError.NoEncontrado, resultado.Tipo);
    }

    [Fact]
    public async Task Obtener_inexistente_es_no_encontrado()
    {
        var resultado = await _servicio.ObtenerAsync(999);

        Assert.Equal(TipoError.NoEncontrado, resultado.Tipo);
    }

    [Fact]
    public async Task Listar_respeta_el_filtro_de_estado()
    {
        _repositorio.Agregar("1", "Ana");
        _repositorio.Agregar("2", "Luis", estado: false);

        var activos = await _servicio.ListarAsync(new FiltroClientes());
        var todos = await _servicio.ListarAsync(new FiltroClientes { Estado = null });

        Assert.Single(activos);
        Assert.Equal(2, todos.Count);
    }

    private static ClienteInput Input(string ciNit, string razonSocial, string? correo = null) =>
        new() { CiNit = ciNit, RazonSocial = razonSocial, Correo = correo };
}
