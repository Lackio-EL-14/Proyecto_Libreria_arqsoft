(() => {
    const POLL_INTERVAL_MS = 2000;
    const POLL_MAX_ATTEMPTS = 10;
    const MIN_REASON_LENGTH = 10;
    const MAX_REASON_LENGTH = 250;

    // Mismo formato que el carrito, las tablas del servidor y los PDF: «Bs. 1.234,50».
    const currency = new Intl.NumberFormat("es-BO", { minimumFractionDigits: 2, maximumFractionDigits: 2 });

    function formatCurrency(value) {
        return `Bs. ${currency.format(Number(value ?? 0))}`;
    }

    function normalizeText(value) {
        return (value || "").trim().replace(/\s+/g, " ");
    }

    function setHidden(element, hidden) {
        if (!element) {
            return;
        }
        element.classList.toggle("ventas-oculto", hidden);
    }

    function setText(id, value) {
        const element = document.getElementById(id);
        if (element) {
            element.textContent = value ?? "—";
        }
    }

    function openDialog(dialog) {
        if (typeof dialog.showModal === "function") {
            dialog.showModal();
            return;
        }
        dialog.setAttribute("open", "");
        dialog.style.display = "block";
    }

    function createCell(text, className) {
        const cell = document.createElement("td");
        cell.textContent = text;
        if (className) {
            cell.className = className;
        }
        return cell;
    }

    function renderLines(lines, includeProfit) {
        const tbody = document.getElementById("detalle-lineas-cuerpo");
        if (!tbody) {
            return;
        }
        tbody.innerHTML = "";
        for (const line of lines) {
            const row = document.createElement("tr");
            row.appendChild(createCell(line.productoNombre));
            row.appendChild(createCell(String(line.cantidad), "num"));
            row.appendChild(createCell(formatCurrency(line.precioUnitario), "num"));
            row.appendChild(createCell(formatCurrency(line.importe), "num"));
            if (includeProfit) {
                row.appendChild(createCell(formatCurrency(line.ganancia), "num"));
            }
            tbody.appendChild(row);
        }
    }

    function renderHistory(history) {
        const tbody = document.getElementById("detalle-historial-cuerpo");
        if (!tbody) {
            return;
        }
        tbody.innerHTML = "";
        for (const item of history) {
            const row = document.createElement("tr");
            row.appendChild(createCell(item.fecha));
            row.appendChild(createCell(item.transicion));
            row.appendChild(createCell(item.usuario));
            row.appendChild(createCell(item.motivo || "—"));
            tbody.appendChild(row);
        }
    }

    function renderReason(data) {
        const block = document.getElementById("detalle-motivo-bloque");
        if (data.motivoRechazo) {
            setText("detalle-motivo-titulo", "Motivo de rechazo");
            setText("detalle-motivo-texto", data.motivoRechazo);
            setText("detalle-motivo-meta", "");
            setHidden(block, false);
            return;
        }
        if (data.motivoAnulacion) {
            setText("detalle-motivo-titulo", "Motivo de anulación");
            setText("detalle-motivo-texto", data.motivoAnulacion);
            const meta = data.anuladoPor && data.fechaAnulacion
                ? `Anulado por ${data.anuladoPor} el ${data.fechaAnulacion}`
                : "";
            setText("detalle-motivo-meta", meta);
            setHidden(block, false);
            return;
        }
        setHidden(block, true);
    }

    function renderDetail(data) {
        setText("venta-detalle-titulo", `Detalle de venta #${data.id}`);
        setText("detalle-numero", `#${data.id}`);
        setText("detalle-fecha", data.fechaCreacion);
        setText("detalle-vendedor", data.vendedorIniciales);
        setText("detalle-cliente", data.clienteRazonSocial);
        setText("detalle-cinit", data.clienteCiNit);
        setText("detalle-total", formatCurrency(data.total));
        setText("detalle-creado-por", `${data.creadoPor} (${data.fechaCreacion})`);

        const badge = document.getElementById("detalle-estado-badge");
        if (badge) {
            badge.textContent = data.estado;
            badge.className = `badge ${data.claseBadge || ""}`.trim();
        }

        if (data.esAdministrador) {
            setText("detalle-ganancia", formatCurrency(data.ganancia));
        }

        const modBlock = document.getElementById("detalle-modificado-bloque");
        if (data.modificadoPor && data.fechaModificacion) {
            setText("detalle-modificado-por", `${data.modificadoPor} (${data.fechaModificacion})`);
            setHidden(modBlock, false);
        } else {
            setHidden(modBlock, true);
        }

        renderReason(data);
        renderLines(data.lineas || [], Boolean(data.esAdministrador));
        renderHistory(data.historial || []);
    }

    async function loadDetail(detailUrl, protectedId) {
        const dialog = document.getElementById("venta-detalle-modal");
        const loader = document.getElementById("venta-detalle-cargando");
        const errorBox = document.getElementById("venta-detalle-error");
        const content = document.getElementById("venta-detalle-contenido");
        if (!dialog) {
            return;
        }

        setHidden(loader, false);
        setHidden(errorBox, true);
        setHidden(content, true);
        openDialog(dialog);

        try {
            const url = `${detailUrl}&id=${encodeURIComponent(protectedId)}`;
            const response = await fetch(url, { headers: { "X-Requested-With": "fetch" } });
            const payload = await response.json().catch(() => null);
            if (!response.ok || !payload) {
                throw new Error(payload?.mensaje || "No se pudo cargar el detalle de la venta.");
            }
            renderDetail(payload);
            setHidden(content, false);
        } catch (error) {
            errorBox.textContent = error.message || "No se pudo cargar el detalle de la venta.";
            setHidden(errorBox, false);
        } finally {
            setHidden(loader, true);
        }
    }

    function resolveAnnulmentElements() {
        const dialog = document.getElementById("venta-anulacion-modal");
        const idField = document.getElementById("anulacion-venta-id");
        const reasonField = document.getElementById("anulacion-motivo");
        return dialog && idField && reasonField ? { dialog, idField, reasonField } : null;
    }

    function openAnnulmentModal(trigger) {
        const elements = resolveAnnulmentElements();
        if (!elements) {
            return;
        }

        elements.idField.value = trigger.dataset.ventaId || "";
        setText(
            "anulacion-venta-resumen",
            `#${trigger.dataset.ventaNumero} · ${trigger.dataset.ventaCliente} (${trigger.dataset.ventaTotal})`);
        elements.reasonField.value = "";
        setText("anulacion-motivo-contador", `0 / ${MAX_REASON_LENGTH}`);
        setHidden(document.getElementById("anulacion-motivo-error"), true);
        openDialog(elements.dialog);
        elements.reasonField.focus();
    }

    function isValidReasonLength(length) {
        return length >= MIN_REASON_LENGTH && length <= MAX_REASON_LENGTH;
    }

    function wireAnnulmentForm() {
        const form = document.getElementById("venta-anulacion-form");
        const reasonField = document.getElementById("anulacion-motivo");
        const errorBox = document.getElementById("anulacion-motivo-error");
        if (!form || !reasonField) {
            return;
        }

        reasonField.addEventListener("input", () => {
            const length = normalizeText(reasonField.value).length;
            setText("anulacion-motivo-contador", `${length} / ${MAX_REASON_LENGTH}`);
            if (isValidReasonLength(length)) {
                setHidden(errorBox, true);
            }
        });

        form.addEventListener("submit", (event) => {
            if (!isValidReasonLength(normalizeText(reasonField.value).length)) {
                event.preventDefault();
                if (errorBox) {
                    errorBox.textContent = "El motivo de anulación debe tener entre 10 y 250 caracteres.";
                    setHidden(errorBox, false);
                }
                reasonField.focus();
            }
        });
    }

    function showTrackingNotice(message, isError) {
        const banner = document.getElementById("ventas-aviso-seguimiento");
        if (!banner) {
            return;
        }
        banner.textContent = message;
        banner.className = isError ? "mensaje mensaje--error" : "mensaje mensaje--exito";
    }

    function updateRowState(row, payload) {
        row.dataset.ventaEstado = payload.estado;
        row.dataset.ventaFinal = String(Boolean(payload.esFinal));
        const badge = row.querySelector("[data-venta-badge]");
        if (badge) {
            badge.textContent = payload.estado;
            badge.className = `badge ${payload.claseBadge || ""}`.trim();
        }
        if (payload.estado !== "Completada") {
            const annulButton = row.querySelector("[data-anular-trigger]");
            if (annulButton) {
                annulButton.remove();
            }
        }
    }

    function notifyRollbackOrFinal(numero, previousState, payload) {
        if (previousState === "Anulando" && payload.estado === "Completada") {
            const detail = payload.motivo ? `: ${payload.motivo}` : ".";
            showTrackingNotice(`No se pudo completar la anulación de la venta #${numero}${detail}`, true);
            return;
        }
        showTrackingNotice(`La venta #${numero} cambió a estado ${payload.estado}.`, false);
    }

    function notifyStateTransition(numero, previousState, payload) {
        if (payload.estado === "Rechazada") {
            showTrackingNotice(`La venta #${numero} fue rechazada: ${payload.motivo || "sin motivo"}.`, true);
            return;
        }
        if (payload.estado === "Anulada") {
            showTrackingNotice(`La venta #${numero} fue anulada correctamente y el stock fue restaurado.`, false);
            return;
        }
        notifyRollbackOrFinal(numero, previousState, payload);
    }

    function startPollingNonFinalRows(tableContainer) {
        const stateUrl = tableContainer.dataset.estadoUrl;
        if (!stateUrl || tableContainer.dataset.hayEnProceso !== "true") {
            return;
        }

        let attempts = 0;
        const timer = window.setInterval(async () => {
            const pendingRows = Array.from(tableContainer.querySelectorAll("tr[data-venta-final='false']"));
            if (pendingRows.length === 0) {
                window.clearInterval(timer);
                return;
            }

            attempts += 1;
            for (const row of pendingRows) {
                const protectedId = row.dataset.ventaId;
                const previousState = row.dataset.ventaEstado;
                try {
                    const response = await fetch(`${stateUrl}&id=${encodeURIComponent(protectedId)}`);
                    if (!response.ok) {
                        continue;
                    }
                    const payload = await response.json();
                    if (payload.estado && payload.estado !== previousState) {
                        updateRowState(row, payload);
                        notifyStateTransition(row.dataset.ventaNumero, previousState, payload);
                    }
                } catch {
                }
            }

            if (attempts >= POLL_MAX_ATTEMPTS) {
                window.clearInterval(timer);
            }
        }, POLL_INTERVAL_MS);
    }

    document.addEventListener("DOMContentLoaded", () => {
        wireAnnulmentForm();

        const tableContainer = document.querySelector("[data-ventas-tabla]");
        if (!tableContainer) {
            return;
        }

        const detailUrl = tableContainer.dataset.detalleUrl;
        tableContainer.addEventListener("click", (event) => {
            const annulTrigger = event.target.closest("[data-anular-trigger]");
            if (annulTrigger) {
                openAnnulmentModal(annulTrigger);
                return;
            }
            const detailTrigger = event.target.closest("[data-detalle-trigger]");
            if (detailTrigger && detailUrl) {
                loadDetail(detailUrl, detailTrigger.dataset.ventaId);
            }
        });

        startPollingNonFinalRows(tableContainer);
    });
})();
