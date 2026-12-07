(() => {
    'use strict';

    const registro = document.getElementById('registro-venta');
    if (!registro) return;

    // Estado exclusivo de esta página: no se persiste en servidor ni en almacenamiento local.
    const carrito = new Map();
    let clienteSeleccionado = null;
    let productosEncontrados = [];
    const lineas = document.getElementById('lineas-carrito');
    const mensaje = document.getElementById('mensaje-carrito');
    const botonAltaCliente = document.getElementById('registrar-cliente');
    const modalAltaCliente = document.getElementById('cliente-alta-modal');
    const formularioAltaCliente = modalAltaCliente.querySelector('form');
    const campoBusquedaCliente = document.getElementById('cliente-ci-nit');
    const errorAltaCliente = document.getElementById('alta-cliente-error');
    const estadoAltaCliente = document.getElementById('alta-cliente-estado');
    const erroresAltaCliente = Array.from(formularioAltaCliente.querySelectorAll('[data-cliente-error]'));
    let ciNitSinResultados = '';
    let guardandoCliente = false;
    const botonGuardarVenta = document.getElementById('guardar-venta');
    const modalVenta = document.getElementById('venta-confirmacion-modal');
    const formularioVenta = modalVenta.querySelector('form');
    const mensajeVenta = document.getElementById('mensaje-venta');
    const exitoVenta = document.getElementById('venta-exito');
    const errorConfirmacionVenta = document.getElementById('confirmar-venta-error');
    const estadoConfirmacionVenta = document.getElementById('confirmar-venta-estado');
    let guardandoVenta = false;
    let resultadoVentaIncierto = false;
    let solicitudVenta = null;
    let resumenVenta = null;
    let controlesEdicionVenta = null;
    const moneda = new Intl.NumberFormat('es-BO', {
        minimumFractionDigits: 2,
        maximumFractionDigits: 2
    });
    const precioEnCentavos = precio => Math.round(precio * 100);
    const mostrarImporte = centavos => `Bs. ${moneda.format(centavos / 100)}`;

    function crearElemento(etiqueta, texto, clase) {
        const elemento = document.createElement(etiqueta);
        if (texto !== undefined) elemento.textContent = texto;
        if (clase) elemento.className = clase;
        return elemento;
    }

    function crearBoton(texto, clase, accion) {
        const boton = crearElemento('button', texto, clase);
        boton.type = 'button';
        boton.addEventListener('click', accion);
        return boton;
    }

    function calcularTotalCentavos() {
        let total = 0;
        for (const linea of carrito.values()) {
            total += linea.cantidad * precioEnCentavos(linea.precioVenta);
        }
        return total;
    }

    function actualizarEstadoGuardar() {
        botonGuardarVenta.disabled = guardandoVenta || guardandoCliente || carrito.size === 0 || clienteSeleccionado === null || hayCantidadesInvalidas();
        botonGuardarVenta.textContent = resultadoVentaIncierto ? 'Reintentar guardado' : 'Guardar venta';
    }

    function hayCantidadesInvalidas() {
        return Array.from(carrito.values()).some(linea => linea.cantidadInvalida === true);
    }

    function mostrarEstadoCantidades() {
        const invalida = Array.from(carrito.values()).find(linea => linea.cantidadInvalida);
        mensaje.textContent = invalida
            ? `La cantidad de ${invalida.nombre} debe ser un entero entre 1 y ${invalida.stock}.`
            : '';
    }

    function ventaBloqueada() {
        return guardandoVenta || resultadoVentaIncierto;
    }

    function actualizarTotal() {
        document.getElementById('total-venta').textContent = hayCantidadesInvalidas() ? '—' : mostrarImporte(calcularTotalCentavos());
        // Dato sumariado junto al total: productos distintos y unidades del carrito.
        const unidades = Array.from(carrito.values()).reduce((suma, linea) => suma + (linea.cantidadInvalida ? 0 : linea.cantidad), 0);
        document.getElementById('resumen-venta').textContent = carrito.size === 0 || hayCantidadesInvalidas()
            ? ''
            : `(${carrito.size} ${carrito.size === 1 ? 'producto' : 'productos'}, ${unidades} ${unidades === 1 ? 'unidad' : 'unidades'})`;
        document.getElementById('carrito-vacio').hidden = carrito.size > 0;
        document.getElementById('tabla-carrito').hidden = carrito.size === 0;
        actualizarEstadoGuardar();
    }

    function renderizarCarrito() {
        lineas.replaceChildren();
        for (const [id, linea] of carrito) {
            const fila = crearElemento('tr');
            fila.append(
                crearElemento('td', linea.descripcionEspecifica ? `${linea.nombre} — ${linea.descripcionEspecifica}` : linea.nombre),
                crearElemento('td', mostrarImporte(precioEnCentavos(linea.precioVenta)), 'num'),
                crearElemento('td', String(linea.stock), 'num')
            );

            const celdaCantidad = crearElemento('td');
            const cantidad = crearElemento('input', undefined, 'form-control venta-cantidad');
            cantidad.type = 'number';
            cantidad.min = '1';
            cantidad.max = String(linea.stock);
            cantidad.step = '1';
            cantidad.value = linea.cantidadInvalida ? linea.cantidadIngresada : String(linea.cantidad);
            if (linea.cantidadInvalida) {
                cantidad.setCustomValidity(`La cantidad debe estar entre 1 y ${linea.stock}.`);
                cantidad.setAttribute('aria-invalid', 'true');
            }
            cantidad.setAttribute('aria-label', `Cantidad de ${linea.nombre}`);
            cantidad.setAttribute('aria-describedby', 'mensaje-carrito');
            const subtotal = crearElemento('td',
                linea.cantidadInvalida ? '—' : mostrarImporte(linea.cantidad * precioEnCentavos(linea.precioVenta)), 'num venta-subtotal');

            function actualizarCantidad() {
                if (ventaBloqueada()) return;
                const valor = Number(cantidad.value);
                linea.cantidadIngresada = cantidad.value;
                linea.cantidadInvalida = cantidad.value.trim() === '' || !Number.isInteger(valor) || valor < 1 || valor > linea.stock;
                if (linea.cantidadInvalida) {
                    cantidad.setCustomValidity(`La cantidad debe estar entre 1 y ${linea.stock}.`);
                    cantidad.setAttribute('aria-invalid', 'true');
                    subtotal.textContent = '—';
                } else {
                    cantidad.setCustomValidity('');
                    cantidad.removeAttribute('aria-invalid');
                    linea.cantidad = valor;
                    subtotal.textContent = mostrarImporte(valor * precioEnCentavos(linea.precioVenta));
                }
                mostrarEstadoCantidades();
                actualizarTotal();
                renderizarProductos();
            }

            cantidad.addEventListener('input', actualizarCantidad);
            cantidad.addEventListener('change', actualizarCantidad);
            celdaCantidad.append(cantidad);

            const acciones = crearElemento('td', undefined, 'col-acciones');
            const quitar = crearBoton('Quitar', 'btn-table btn-table--danger', () => {
                if (ventaBloqueada()) return;
                carrito.delete(id);
                mensaje.textContent = '';
                renderizarCarrito();
                renderizarProductos();
            });
            quitar.setAttribute('aria-label', `Quitar ${linea.nombre} del carrito`);
            acciones.append(quitar);
            fila.append(celdaCantidad, subtotal, acciones);
            lineas.append(fila);
        }
        mostrarEstadoCantidades();
        actualizarTotal();
    }

    function agregarProducto(producto) {
        if (ventaBloqueada()) return;
        const existente = carrito.get(producto.id);
        if (existente?.cantidadInvalida) return;
        const cantidad = (existente?.cantidad ?? 0) + 1;
        if (cantidad > producto.stock) {
            mensaje.textContent = `No puede agregar más unidades de ${producto.nombre}: stock disponible ${producto.stock}.`;
            return;
        }

        carrito.set(producto.id, { ...producto, cantidad });
        mensaje.textContent = '';
        renderizarCarrito();
        renderizarProductos();
    }

    function renderizarProductos() {
        const resultados = document.getElementById('resultados-productos');
        resultados.replaceChildren();
        for (const producto of productosEncontrados) {
            const item = crearElemento('li', undefined, 'venta-resultado');
            const informacion = crearElemento('div');
            informacion.append(
                crearElemento('strong', producto.nombre),
                crearElemento('small', `${mostrarImporte(precioEnCentavos(producto.precioVenta))} · Stock: ${producto.stock}`)
            );
            const cantidad = carrito.get(producto.id)?.cantidad ?? 0;
            const agregar = crearBoton(producto.stock === 0 ? 'Sin stock' : 'Agregar',
                'btn btn--primary', () => agregarProducto(producto));
            agregar.disabled = cantidad >= producto.stock || carrito.get(producto.id)?.cantidadInvalida === true;
            agregar.setAttribute('aria-label', `Agregar ${producto.nombre} al carrito`);
            if (agregar.disabled) agregar.title = 'No hay más unidades disponibles para agregar.';
            item.append(informacion, agregar);
            resultados.append(item);
        }
    }

    function actualizarCliente() {
        document.getElementById('cliente-seleccionado').textContent = clienteSeleccionado
            ? `${clienteSeleccionado.razonSocial} · CI/NIT: ${clienteSeleccionado.ciNit}`
            : 'Ningún cliente seleccionado.';
        document.getElementById('quitar-cliente').hidden = clienteSeleccionado === null;
        actualizarEstadoGuardar();
    }

    function renderizarClientes(clientes) {
        const resultados = document.getElementById('resultados-clientes');
        resultados.replaceChildren();
        for (const cliente of clientes) {
            const item = crearElemento('li', undefined, 'venta-resultado');
            const informacion = crearElemento('div');
            informacion.append(
                crearElemento('strong', cliente.razonSocial),
                crearElemento('small', `CI/NIT: ${cliente.ciNit}`)
            );
            const seleccionar = crearBoton('Seleccionar', 'btn btn--secondary', () => {
                if (ventaBloqueada()) return;
                clienteSeleccionado = cliente;
                actualizarCliente();
            });
            seleccionar.setAttribute('aria-label', `Seleccionar a ${cliente.razonSocial}, CI/NIT ${cliente.ciNit}`);
            item.append(informacion, seleccionar);
            resultados.append(item);
        }
    }

    function conectarBuscador(formularioId, campoId, estadoId, resultadosId, url, parametro, renderizar, ayuda, sinResultados, opciones = {}) {
        const formulario = document.getElementById(formularioId);
        const campo = document.getElementById(campoId);
        const estado = document.getElementById(estadoId);
        const resultados = document.getElementById(resultadosId);
        let temporizador;
        let controlador;
        let version = 0;

        function cancelarBusqueda() {
            clearTimeout(temporizador);
            controlador?.abort();
            ++version;
            renderizar([]);
            resultados.setAttribute('aria-busy', 'false');
            opciones.alIniciar?.();
        }

        function programarBusqueda(demora) {
            if (ventaBloqueada()) return;
            cancelarBusqueda();
            const versionActual = version;
            const texto = campo.value.trim();
            if (!texto) {
                estado.textContent = ayuda;
                return;
            }

            estado.textContent = 'Buscando…';
            resultados.setAttribute('aria-busy', 'true');
            temporizador = setTimeout(async () => {
                controlador = new AbortController();
                try {
                    const destino = new URL(url, window.location.origin);
                    destino.searchParams.set(parametro, texto);
                    const respuesta = await fetch(destino, {
                        signal: controlador.signal,
                        credentials: 'same-origin',
                        cache: 'no-store',
                        headers: { Accept: 'application/json' }
                    });
                    if (!respuesta.ok || respuesta.redirected) throw new Error('No se pudo realizar la búsqueda.');
                    const datos = await respuesta.json();
                    if (versionActual !== version) return;
                    renderizar(datos);
                    estado.textContent = datos.length > 0
                        ? `${datos.length} ${datos.length === 1 ? 'resultado' : 'resultados'}.`
                        : sinResultados;
                    opciones.alFinalizar?.(datos, texto);
                } catch (error) {
                    if (versionActual !== version || error.name === 'AbortError') return;
                    estado.textContent = 'No se pudo realizar la búsqueda. Revise su conexión y sesión e intente nuevamente.';
                } finally {
                    if (versionActual === version) resultados.setAttribute('aria-busy', 'false');
                }
            }, demora);
        }

        formulario.addEventListener('submit', event => {
            event.preventDefault();
            programarBusqueda(0);
        });
        campo.addEventListener('input', () => programarBusqueda(250));
        return cancelarBusqueda;
    }

    const cancelarBusquedaProductos = conectarBuscador('buscar-producto', 'producto-nombre', 'estado-productos', 'resultados-productos',
        registro.dataset.productosUrl, 'nombre', productos => {
            productosEncontrados = productos;
            renderizarProductos();
        }, 'Escriba un nombre para buscar productos.', 'No se encontraron productos con ese nombre.');
    const cancelarBusquedaClientes = conectarBuscador('buscar-cliente', 'cliente-ci-nit', 'estado-clientes', 'resultados-clientes',
        registro.dataset.clientesUrl, 'ciNit', renderizarClientes,
        'Escriba el CI/NIT para buscar un cliente.', 'No se encontraron clientes con ese CI/NIT.', {
            alIniciar: () => {
                ciNitSinResultados = '';
                botonAltaCliente.hidden = true;
            },
            alFinalizar: (clientes, ciNit) => {
                ciNitSinResultados = clientes.length === 0 ? ciNit : '';
                botonAltaCliente.hidden = clientes.length !== 0;
            }
        });

    function limpiarErroresAlta() {
        errorAltaCliente.textContent = '';
        errorAltaCliente.hidden = true;
        for (const error of erroresAltaCliente) {
            error.textContent = '';
            formularioAltaCliente.elements.namedItem(error.dataset.clienteError)?.removeAttribute('aria-invalid');
        }
    }

    function mostrarErroresAlta(errores) {
        limpiarErroresAlta();
        const generales = [];
        for (const [campo, texto] of Object.entries(errores)) {
            const destino = erroresAltaCliente.find(error => error.dataset.clienteError === campo);
            if (destino) {
                destino.textContent = texto;
                formularioAltaCliente.elements.namedItem(campo)?.setAttribute('aria-invalid', 'true');
            } else {
                generales.push(texto);
            }
        }
        errorAltaCliente.textContent = generales.length > 0
            ? generales.join(' ')
            : 'Revise los campos señalados.';
        errorAltaCliente.hidden = false;
    }

    function enfocarErrorAlta() {
        const campo = erroresAltaCliente.find(error => error.textContent !== '');
        if (campo) {
            formularioAltaCliente.elements.namedItem(campo.dataset.clienteError).focus();
        } else {
            errorAltaCliente.focus();
        }
    }

    // Las reglas se comprueban con ClienteValidator en el servidor y se muestran en el modal.
    formularioAltaCliente.noValidate = true;
    botonAltaCliente.addEventListener('click', event => {
        if (guardandoCliente || ventaBloqueada() || !ciNitSinResultados) {
            event.preventDefault();
            event.stopImmediatePropagation();
            return;
        }
        formularioAltaCliente.reset();
        limpiarErroresAlta();
        estadoAltaCliente.textContent = '';
        formularioAltaCliente.elements.namedItem('Input.CiNit').value = ciNitSinResultados;
        // El componente compartido abre el diálogo con este mismo botón.
        requestAnimationFrame(() => {
            if (modalAltaCliente.open) formularioAltaCliente.elements.namedItem('Input.CiNit').focus();
        });
    });

    // Evitar cerrar el modal mientras el servidor procesa el registro.
    function impedirCierreDuranteGuardado(event) {
        if (guardandoCliente) {
            event.preventDefault();
            event.stopImmediatePropagation();
        }
    }
    modalAltaCliente.addEventListener('click', impedirCierreDuranteGuardado, true);
    // Un clic activado por teclado no tiene coordenadas de puntero: no es un clic en el fondo.
    modalAltaCliente.addEventListener('click', event => {
        if (event.detail === 0 && event.target !== modalAltaCliente) event.stopImmediatePropagation();
    });
    modalAltaCliente.addEventListener('cancel', impedirCierreDuranteGuardado);
    modalAltaCliente.addEventListener('keydown', event => {
        if (event.key === 'Escape') impedirCierreDuranteGuardado(event);
    }, true);

    formularioAltaCliente.addEventListener('submit', async event => {
        event.preventDefault();
        if (guardandoCliente || ventaBloqueada()) return;

        // Tomar los datos y el token antifalsificación antes de deshabilitar los controles.
        const datos = new FormData(formularioAltaCliente);
        const controles = Array.from(formularioAltaCliente.querySelectorAll('input:not([type="hidden"]), button'));
        const estadosPrevios = controles.map(control => control.disabled);
        guardandoCliente = true;
        actualizarEstadoGuardar();
        let guardado = false;
        controles.forEach(control => { control.disabled = true; });
        formularioAltaCliente.setAttribute('aria-busy', 'true');
        limpiarErroresAlta();
        estadoAltaCliente.textContent = 'Guardando cliente…';

        try {
            const respuesta = await fetch(formularioAltaCliente.action, {
                method: 'POST',
                body: datos,
                credentials: 'same-origin',
                cache: 'no-store',
                headers: { Accept: 'application/json' }
            });
            if (respuesta.redirected || respuesta.status === 401 || respuesta.status === 403) {
                throw new Error('La sesión no está disponible.');
            }
            const resultado = await respuesta.json();
            if (resultado.clienteRegistrado) {
                cancelarBusquedaClientes();
                clienteSeleccionado = null;
                actualizarCliente();
                campoBusquedaCliente.value = String(datos.get('Input.CiNit') || '');
                document.getElementById('estado-clientes').textContent = resultado.mensaje;
                modalAltaCliente.close();
                guardado = true;
                return;
            }
            if (!respuesta.ok || !resultado.exitoso || !resultado.cliente) {
                mostrarErroresAlta(resultado.errores && Object.keys(resultado.errores).length > 0
                    ? resultado.errores
                    : { '': 'No se pudo registrar el cliente. Intente nuevamente.' });
                return;
            }

            cancelarBusquedaClientes();
            clienteSeleccionado = resultado.cliente;
            campoBusquedaCliente.value = resultado.cliente.ciNit;
            renderizarClientes([resultado.cliente]);
            actualizarCliente();
            document.getElementById('estado-clientes').textContent = 'Cliente registrado y seleccionado.';
            guardado = true;
            modalAltaCliente.close();
        } catch {
            mostrarErroresAlta({ '': 'No se pudo confirmar el registro. Revise su conexión y sesión, y busque el CI/NIT antes de volver a guardar.' });
        } finally {
            guardandoCliente = false;
            actualizarEstadoGuardar();
            controles.forEach((control, indice) => { control.disabled = estadosPrevios[indice]; });
            formularioAltaCliente.setAttribute('aria-busy', 'false');
            estadoAltaCliente.textContent = '';
            if (guardado) {
                document.getElementById('cliente-seleccionado').focus();
            } else {
                enfocarErrorAlta();
            }
        }
    });

    document.getElementById('quitar-cliente').addEventListener('click', () => {
        if (ventaBloqueada()) return;
        clienteSeleccionado = null;
        actualizarCliente();
    });

    function nuevaSolicitudId() {
        if (typeof crypto.randomUUID === 'function') return crypto.randomUUID();
        const bytes = crypto.getRandomValues(new Uint8Array(16));
        bytes[6] = (bytes[6] & 15) | 64;
        bytes[8] = (bytes[8] & 63) | 128;
        const hex = Array.from(bytes, valor => valor.toString(16).padStart(2, '0')).join('');
        return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
    }

    function mostrarErrorVenta(texto) {
        mensajeVenta.textContent = texto;
        errorConfirmacionVenta.textContent = texto;
        errorConfirmacionVenta.hidden = false;
    }

    function mostrarResumenVenta() {
        document.getElementById('confirmar-venta-cliente').textContent = resumenVenta.cliente;
        document.getElementById('confirmar-venta-items').textContent = String(resumenVenta.items);
        document.getElementById('confirmar-venta-unidades').textContent = String(resumenVenta.unidades);
        document.getElementById('confirmar-venta-total').textContent = mostrarImporte(resumenVenta.totalCentavos);
    }

    function bloquearEdicionVenta(bloquear) {
        if (bloquear && controlesEdicionVenta === null) {
            controlesEdicionVenta = Array.from(registro.querySelectorAll('button, input'))
                .filter(control => control !== botonGuardarVenta)
                .map(control => ({ control, deshabilitado: control.disabled }));
            controlesEdicionVenta.forEach(({ control }) => { control.disabled = true; });
        } else if (!bloquear && controlesEdicionVenta !== null) {
            controlesEdicionVenta.forEach(({ control, deshabilitado }) => { control.disabled = deshabilitado; });
            controlesEdicionVenta = null;
        }
        actualizarEstadoGuardar();
    }

    botonGuardarVenta.addEventListener('click', event => {
        if (guardandoVenta || guardandoCliente || carrito.size === 0 || clienteSeleccionado === null || hayCantidadesInvalidas()) {
            event.preventDefault();
            event.stopImmediatePropagation();
            mensajeVenta.textContent = 'Seleccione un cliente y agregue productos antes de guardar la venta.';
            return;
        }

        if (!resultadoVentaIncierto) {
            for (const cantidad of lineas.querySelectorAll('input')) {
                if (!cantidad.reportValidity()) {
                    event.preventDefault();
                    event.stopImmediatePropagation();
                    mensajeVenta.textContent = 'Revise las cantidades del carrito antes de guardar.';
                    return;
                }
            }

            solicitudVenta = {
                solicitudId: nuevaSolicitudId(),
                clienteId: clienteSeleccionado.id,
                lineas: Array.from(carrito, ([productoId, linea]) => ({ productoId, cantidad: linea.cantidad }))
            };
            resumenVenta = {
                cliente: `${clienteSeleccionado.razonSocial} · CI/NIT: ${clienteSeleccionado.ciNit}`,
                items: carrito.size,
                unidades: Array.from(carrito.values()).reduce((total, linea) => total + linea.cantidad, 0),
                totalCentavos: calcularTotalCentavos()
            };
            mensajeVenta.textContent = '';
            errorConfirmacionVenta.hidden = true;
            errorConfirmacionVenta.textContent = '';
        }

        exitoVenta.hidden = true;
        estadoConfirmacionVenta.textContent = '';
        mostrarResumenVenta();
        // El botón solo abre el modal compartido; el POST ocurre al confirmar su formulario.
    });

    function impedirCierreVenta(event) {
        if (guardandoVenta) {
            event.preventDefault();
            event.stopImmediatePropagation();
        }
    }
    modalVenta.addEventListener('click', impedirCierreVenta, true);
    modalVenta.addEventListener('cancel', impedirCierreVenta);
    modalVenta.addEventListener('keydown', event => {
        if (event.key === 'Escape') impedirCierreVenta(event);
    }, true);
    modalVenta.addEventListener('click', event => {
        if (event.detail === 0 && event.target !== modalVenta) event.stopImmediatePropagation();
    });

    async function consultarEstadoVenta(id) {
        const destino = new URL(registro.dataset.estadoUrl, window.location.origin);
        destino.searchParams.set('id', String(id));
        const limite = performance.now() + 20000;
        while (performance.now() < limite) {
            await new Promise(resolve => setTimeout(resolve, Math.min(1000, limite - performance.now())));
            const restante = limite - performance.now();
            if (restante <= 0) break;
            const controlador = new AbortController();
            const tiempo = setTimeout(() => controlador.abort(), restante);
            try {
                const respuesta = await fetch(destino, {
                    signal: controlador.signal,
                    credentials: 'same-origin',
                    cache: 'no-store',
                    headers: { Accept: 'application/json' }
                });
                if (respuesta.redirected || respuesta.status === 401 || respuesta.status === 403) break;
                if (!respuesta.ok) continue;
                const estado = await respuesta.json();
                if (estado.id === id && ['Completada', 'Rechazada', 'Anulada'].includes(estado.estado)) {
                    return estado;
                }
            } catch {
                // Un fallo de lectura no autoriza repetir el POST: se sigue consultando hasta el límite.
            } finally {
                clearTimeout(tiempo);
            }
        }
        return null;
    }

    formularioVenta.addEventListener('submit', async event => {
        event.preventDefault();
        if (guardandoVenta || !solicitudVenta || !modalVenta.open) return;

        const token = formularioVenta.elements.namedItem('__RequestVerificationToken')?.value;
        if (!token) {
            mostrarErrorVenta('No se pudo validar el formulario. Actualice la página antes de registrar una venta.');
            return;
        }

        const controlesModal = Array.from(formularioVenta.querySelectorAll('button'));
        const estadosPrevios = controlesModal.map(control => control.disabled);
        guardandoVenta = true;
        let guardada = false;
        cancelarBusquedaProductos();
        cancelarBusquedaClientes();
        bloquearEdicionVenta(true);
        controlesModal.forEach(control => { control.disabled = true; });
        formularioVenta.setAttribute('aria-busy', 'true');
        errorConfirmacionVenta.hidden = true;
        mensajeVenta.textContent = '';
        estadoConfirmacionVenta.textContent = 'Procesando venta…';
        // Reservar la pestaña durante el gesto del usuario evita el bloqueo tras el polling.
        let pestaña = null;
        try {
            pestaña = window.open('about:blank', '_blank');
            if (pestaña) {
                pestaña.opener = null;
                pestaña.document.title = 'Comprobante de venta';
                pestaña.document.body.textContent = 'Procesando venta…';
            }
        } catch {
            // Si el navegador bloquea la pestaña, se ofrece el enlace al terminar.
        }

        try {
            const respuesta = await fetch(formularioVenta.action, {
                method: 'POST',
                credentials: 'same-origin',
                cache: 'no-store',
                headers: {
                    Accept: 'application/json',
                    'Content-Type': 'application/json',
                    RequestVerificationToken: token
                },
                body: JSON.stringify(solicitudVenta)
            });
            if (respuesta.redirected || respuesta.status === 401 || respuesta.status === 403) {
                throw new Error('La sesión no está disponible.');
            }
            const resultado = await respuesta.json();
            if (!respuesta.ok || !resultado.exitoso) {
                resultadoVentaIncierto = resultado.reintentarMismaSolicitud !== false;
                mostrarErrorVenta(resultado.mensaje || 'No se pudo guardar la venta. Reintente para comprobar su resultado.');
                return;
            }
            const registrada = resultado.venta;
            if (!registrada || !Number.isInteger(registrada.id) || registrada.id <= 0 ||
                typeof registrada.estado !== 'string') {
                throw new Error('Respuesta de venta incompleta.');
            }

            // La solicitud ya fue aceptada: nunca repetir el POST por un fallo de seguimiento.
            guardada = true;
            resultadoVentaIncierto = false;
            solicitudVenta = null;
            resumenVenta = null;
            const estado = await consultarEstadoVenta(registrada.id);

            if (estado?.estado === 'Rechazada' || estado?.estado === 'Anulada') {
                mensajeVenta.textContent = `Venta ${registrada.id} ${estado.estado.toLowerCase()}. ${estado.motivo || 'Consulte el detalle en Ventas registradas.'}`;
                document.getElementById('estado-productos').textContent = 'Busque nuevamente para consultar el stock actualizado.';
                document.getElementById('estado-clientes').textContent = 'Puede corregir los datos de la venta.';
            } else {
                // Incluso si vence el plazo, la solicitud fue aceptada: evitar una venta duplicada.
                carrito.clear();
                clienteSeleccionado = null;
                campoBusquedaCliente.value = '';
                document.getElementById('producto-nombre').value = '';
                renderizarCarrito();
                actualizarCliente();
                document.getElementById('estado-productos').textContent = 'Busque nuevamente para consultar el stock actualizado.';
                document.getElementById('estado-clientes').textContent = 'Seleccione un cliente para una nueva venta.';
                if (estado?.estado === 'Completada') {
                    exitoVenta.textContent = `Venta ${registrada.id} completada correctamente. `;
                    if (resultado.urlComprobante) {
                        const enlace = crearElemento('a', 'Ver comprobante PDF');
                        enlace.href = resultado.urlComprobante;
                        enlace.target = '_blank';
                        enlace.rel = 'noopener';
                        exitoVenta.append(enlace);
                        try {
                            if (pestaña && !pestaña.closed) {
                                pestaña.location.replace(enlace.href);
                                pestaña = null; // No cerrar la pestaña que ya muestra el PDF.
                            }
                        } catch {
                            // El enlace permanece disponible.
                        }
                    }
                } else {
                    exitoVenta.textContent = `Solicitud de venta ${registrada.id} recibida. No se pudo confirmar su estado final; puede seguir pendiente. Consulte Ventas registradas antes de repetir la operación.`;
                }
                exitoVenta.hidden = false;
            }
            modalVenta.close();
        } catch {
            if (!guardada) {
                resultadoVentaIncierto = true;
                mostrarErrorVenta('No se pudo confirmar el resultado. Se conservó la venta; reintente el guardado sin cambiar sus datos para comprobarla sin duplicarla.');
            } else {
                // La venta fue aceptada, incluso si falló la presentación del resultado.
                carrito.clear();
                clienteSeleccionado = null;
                renderizarCarrito();
                actualizarCliente();
                exitoVenta.textContent = 'Solicitud recibida. Consulte Ventas registradas para comprobar su estado.';
                exitoVenta.hidden = false;
                modalVenta.close();
            }
        } finally {
            if (pestaña && !pestaña.closed) pestaña.close();
            guardandoVenta = false;
            bloquearEdicionVenta(resultadoVentaIncierto);
            controlesModal.forEach((control, indice) => { control.disabled = estadosPrevios[indice]; });
            formularioVenta.setAttribute('aria-busy', 'false');
            estadoConfirmacionVenta.textContent = '';
            if (guardada) {
                if (exitoVenta.hidden) mensajeVenta.focus();
                else exitoVenta.focus();
            } else {
                errorConfirmacionVenta.focus();
            }
        }
    });

    window.addEventListener('beforeunload', event => {
        if (guardandoVenta || resultadoVentaIncierto) {
            event.preventDefault();
            event.returnValue = '';
        }
    });

    actualizarCliente();
    renderizarCarrito();
})();
