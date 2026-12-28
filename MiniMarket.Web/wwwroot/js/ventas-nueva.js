(function () {
    const pos = document.getElementById('pos');
    const urlBuscar = pos.dataset.buscarUrl;
    const urlConfirmar = pos.dataset.confirmarUrl;
    const urlClientes = pos.dataset.clientesUrl;
    const token = document.querySelector('#tokenForm input[name="__RequestVerificationToken"]').value;

    const buscador = document.getElementById('buscador');
    const resultados = document.getElementById('resultados');
    const cuerpoCarrito = document.getElementById('carrito');
    const totalEl = document.getElementById('total');
    const btnConfirmar = document.getElementById('btnConfirmar');
    const mensaje = document.getElementById('mensaje');
    const verCarrito = document.getElementById('verCarrito');
    const pagoEfectivo = document.getElementById('pagoEfectivo');
    const recibidoEl = document.getElementById('recibido');
    const billetesEl = document.getElementById('billetes');
    const devueltaEl = document.getElementById('devuelta');
    const pagoFiado = document.getElementById('pagoFiado');
    const clienteEl = document.getElementById('cliente');
    const infoFiado = document.getElementById('infoFiado');

    // Los cuatro son null si la tienda no tiene comprobantes de crédito fiscal
    const creditoFiscal = document.getElementById('creditoFiscal');
    const datosFiscales = document.getElementById('datosFiscales');
    const rncEl = document.getElementById('rncCliente');
    const nombreFiscalEl = document.getElementById('nombreFiscal');

    const formas = document.querySelectorAll('input[name="formaPago"]');

    const BILLETES = [50, 100, 200, 500, 1000, 2000];

    let carrito = [];     // cada ítem: { id, nombre, precio, stock, cantidad }
    let productos = [];   // la última lista que devolvió el buscador
    let temporizador = null;
    let total = 0;        // lo que suma el carrito
    let clientes = [];    // a quiénes se les puede fiar

    // ---------- Ayudas ----------
    function dinero(n) {
        return Number(n).toLocaleString('es-DO', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    }

    // Evita que un nombre con símbolos como < o & rompa la página
    function esc(texto) {
        return String(texto ?? '').replace(/[&<>"']/g, function (c) {
            return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
        });
    }

    function mostrar(tipo, html) {
        mensaje.innerHTML =
            '<div class="alert alert-' + tipo + ' alert-dismissible fade show" role="alert">' + html +
            '<button type="button" class="btn-close" data-bs-dismiss="alert" aria-label="Cerrar"></button></div>';
        // Si la página está bajada, sube hasta donde se vea el mensaje
        mensaje.scrollIntoView({ block: 'nearest' });
    }

    // ---------- Buscador ----------
    async function buscar() {
        const q = buscador.value.trim();
        try {
            const resp = await fetch(urlBuscar + '?q=' + encodeURIComponent(q));
            if (!resp.ok) throw new Error();
            productos = await resp.json();
            pintarResultados();
        } catch {
            resultados.innerHTML = '<p class="text-danger">No se pudo buscar. Recarga la página.</p>';
        }
    }

    // Texto del stock: solo lleva color cuando hay que prestarle atención
    function textoStock(p) {
        if (p.stockActual <= 0) return '<span class="agotado">Agotado</span>';
        if (p.stockBajo) {
            return '<span class="bajo">' + (p.stockActual === 1 ? 'Queda 1' : 'Quedan ' + p.stockActual) + '</span>';
        }
        return '<span>Stock: ' + p.stockActual + '</span>';
    }

    // Dibuja una tarjeta por producto. Tocar la tarjeta lo agrega al carrito
    function pintarResultados() {
        if (productos.length === 0) {
            resultados.innerHTML =
                '<p class="text-muted">Ningún producto coincide. Prueba con otro nombre o código.</p>';
            return;
        }

        resultados.innerHTML = '';

        productos.forEach(function (p) {
            const enCarrito = carrito.find(function (i) { return i.id === p.id; });

            const tarjeta = document.createElement('button');
            tarjeta.type = 'button';
            tarjeta.className = 'producto' + (enCarrito ? ' en-carrito' : '');
            tarjeta.disabled = p.stockActual <= 0;
            tarjeta.dataset.id = p.id;

            tarjeta.innerHTML =
                '<span class="producto-nombre">' + esc(p.nombre) + '</span>' +
                (p.codigo ? '<span class="producto-codigo">' + esc(p.codigo) + '</span>' : '') +
                '<span class="producto-precio cifra">' + dinero(p.precioVenta) + '</span>' +
                '<span class="producto-pie">' + textoStock(p) +
                (enCarrito ? '<span class="agregado">' + enCarrito.cantidad + ' en carrito</span>' : '') +
                '</span>';

            tarjeta.addEventListener('click', function () { agregar(p); });
            resultados.appendChild(tarjeta);
        });
    }

    // ---------- Carrito ----------
    function agregar(p) {
        const existente = carrito.find(function (i) { return i.id === p.id; });

        if (existente) {
            if (existente.cantidad < existente.stock) {
                existente.cantidad++;
            } else {
                mostrar('warning', 'No hay más stock de "' + esc(p.nombre) + '".');
            }
        } else {
            carrito.push({ id: p.id, nombre: p.nombre, precio: p.precioVenta, stock: p.stockActual, cantidad: 1 });
        }

        actualizar();

        // Al redibujar se pierde el foco: se devuelve a la misma tarjeta
        const tarjeta = resultados.querySelector('[data-id="' + p.id + '"]');
        if (tarjeta) tarjeta.focus({ preventScroll: true });
    }

    function cambiarCantidad(item, valor) {
        if (isNaN(valor) || valor < 1) valor = 1;
        if (valor > item.stock) {
            valor = item.stock;
            mostrar('warning', 'Solo hay ' + item.stock + ' unidades de "' + esc(item.nombre) + '".');
        }
        item.cantidad = valor;
        actualizar();
    }

    // Al redibujar se pierde el foco del teclado: se devuelve al botón que se usó
    function enfocar(id, selector) {
        const linea = cuerpoCarrito.querySelector('[data-id="' + id + '"]');
        const boton = linea.querySelector(selector + ':not(:disabled)')
            ?? linea.querySelector('.cantidad button:not(:disabled)');
        if (boton) boton.focus({ preventScroll: true });
    }

    // Redibuja las dos partes: el carrito y las tarjetas (que dicen cuántos llevas)
    function actualizar() {
        pintarCarrito();
        pintarResultados();
    }

    function pintarCarrito() {
        cuerpoCarrito.innerHTML = '';
        total = 0;
        let articulos = 0;

        if (carrito.length === 0) {
            cuerpoCarrito.innerHTML =
                '<p class="text-muted mb-2">Toca un producto para agregarlo.</p>';
        }

        carrito.forEach(function (item) {
            const subtotal = item.precio * item.cantidad;
            total += subtotal;
            articulos += item.cantidad;

            const linea = document.createElement('div');
            linea.className = 'linea';
            linea.dataset.id = item.id;
            linea.innerHTML =
                '<div><div class="linea-nombre">' + esc(item.nombre) + '</div>' +
                '<div class="linea-detalle">' + dinero(item.precio) + ' c/u</div></div>' +
                '<div class="linea-subtotal cifra">' + dinero(subtotal) + '</div>' +
                '<div class="cantidad">' +
                '<button type="button" class="menos" aria-label="Quitar uno"' +
                (item.cantidad === 1 ? ' disabled' : '') + '>&minus;</button>' +
                '<input type="number" min="1" max="' + item.stock + '" value="' + item.cantidad +
                '" aria-label="Cantidad de ' + esc(item.nombre) + '">' +
                '<button type="button" class="mas" aria-label="Agregar uno"' +
                (item.cantidad >= item.stock ? ' disabled' : '') + '>+</button></div>' +
                '<button type="button" class="quitar" title="Quitar" aria-label="Quitar ' +
                esc(item.nombre) + '">&times;</button>';

            linea.querySelector('.menos').addEventListener('click', function () {
                cambiarCantidad(item, item.cantidad - 1);
                enfocar(item.id, '.menos');
            });
            linea.querySelector('.mas').addEventListener('click', function () {
                cambiarCantidad(item, item.cantidad + 1);
                enfocar(item.id, '.mas');
            });
            linea.querySelector('input').addEventListener('change', function (e) {
                cambiarCantidad(item, parseInt(e.target.value, 10));
            });
            linea.querySelector('.quitar').addEventListener('click', function () {
                carrito = carrito.filter(function (i) { return i.id !== item.id; });
                actualizar();
            });

            cuerpoCarrito.appendChild(linea);
        });

        // Enlace que solo se ve en el celular, junto al total
        verCarrito.hidden = carrito.length === 0;
        verCarrito.textContent = 'Ver carrito (' + articulos + ')';

        totalEl.textContent = dinero(total);
        btnConfirmar.disabled = carrito.length === 0;
        pintarPago();
    }

    // ---------- Pago ----------
    function formaElegida() {
        return document.querySelector('input[name="formaPago"]:checked').value;
    }

    // En centavos enteros: con decimales, JavaScript dice que 0.1 + 0.2 no es 0.3
    function centavos(n) {
        return Math.round(Number(n) * 100);
    }

    function faltaDinero() {
        return recibidoEl.value === '' || centavos(recibidoEl.value) < centavos(total);
    }

    function pintarPago() {
        pagoEfectivo.hidden = formaElegida() !== 'Efectivo';
        pagoFiado.hidden = formaElegida() !== 'Fiado';
        pintarBilletes();
        pintarDevuelta();
        pintarFiado();
    }

    // ---------- Fiado ----------
    // Se piden cada vez que se elige "Fiado", para tener la deuda al día
    async function cargarClientes() {
        const elegido = clienteEl.value;
        try {
            const resp = await fetch(urlClientes);
            if (!resp.ok) throw new Error();
            clientes = await resp.json();
        } catch {
            clientes = [];
            mostrar('danger', 'No se pudieron cargar los clientes. Recarga la página.');
        }

        clienteEl.innerHTML = '<option value="">' +
            (clientes.length === 0 ? 'No hay clientes activos' : 'Elige un cliente') + '</option>' +
            clientes.map(function (c) {
                return '<option value="' + c.id + '">' + esc(c.nombre) + '</option>';
            }).join('');
        clienteEl.value = clientes.some(function (c) { return String(c.id) === elegido; }) ? elegido : '';
        pintarFiado();
    }

    function clienteElegido() {
        return clientes.find(function (c) { return String(c.id) === clienteEl.value; });
    }

    function pasaDelLimite(c) {
        return c.limiteCredito !== null && centavos(c.deuda) + centavos(total) > centavos(c.limiteCredito);
    }

    function pintarFiado() {
        const c = clienteElegido();
        const pasa = Boolean(c) && carrito.length > 0 && pasaDelLimite(c);

        clienteEl.classList.toggle('is-invalid', pasa);
        infoFiado.classList.toggle('falta', pasa);
        if (!c) {
            infoFiado.textContent = '';
            return;
        }

        infoFiado.textContent =
            (c.deuda < 0 ? 'Tiene RD$ ' + dinero(-c.deuda) + ' a favor.' : 'Debe RD$ ' + dinero(c.deuda) + '.') +
            (carrito.length > 0 ? ' Con esta venta: RD$ ' + dinero(c.deuda + total) + '.' : '') +
            (c.limiteCredito !== null ? ' Límite: RD$ ' + dinero(c.limiteCredito) + '.' : '');
    }

    // ---------- Crédito fiscal ----------
    function conCredito() {
        return creditoFiscal !== null && creditoFiscal.checked;
    }

    function pintarCredito() {
        if (creditoFiscal === null) return;
        datosFiscales.hidden = !conCredito();
        rncEl.classList.remove('is-invalid');
        nombreFiscalEl.classList.remove('is-invalid');

        // Si se le fía a un cliente que tiene RNC o cédula, no hay que escribirlos otra vez
        const c = formaElegida() === 'Fiado' ? clienteElegido() : null;
        if (conCredito() && c && c.documento && rncEl.value === '' && nombreFiscalEl.value === '') {
            rncEl.value = c.documento;
            nombreFiscalEl.value = c.nombre;
        }
    }

    // Devuelve true si se puede seguir. El servidor lo revisa otra vez
    function creditoCompleto() {
        if (!conCredito()) return true;

        const digitos = rncEl.value.replace(/[-\s]/g, '');
        rncEl.classList.toggle('is-invalid', !/^(\d{9}|\d{11})$/.test(digitos));
        nombreFiscalEl.classList.toggle('is-invalid', nombreFiscalEl.value.trim() === '');

        const malo = datosFiscales.querySelector('.is-invalid');
        if (malo) malo.focus();
        return !malo;
    }

    // Botones con los billetes que alcanzan para pagar, para no tener que escribir
    function pintarBilletes() {
        billetesEl.innerHTML = '';
        if (carrito.length === 0) return;

        let montos = BILLETES.filter(function (b) { return b > total; }).slice(0, 3);
        if (montos.length === 0) {
            // Más de 2,000: se redondea al próximo millar
            montos = [Math.ceil(total / 1000) * 1000].filter(function (m) { return m > total; });
        }

        agregarBillete('Exacto', total);
        montos.forEach(function (m) { agregarBillete(m.toLocaleString('es-DO'), m); });
    }

    function agregarBillete(texto, monto) {
        const boton = document.createElement('button');
        boton.type = 'button';
        boton.className = 'btn btn-sm btn-outline-secondary';
        boton.textContent = texto;
        boton.addEventListener('click', function () {
            recibidoEl.value = monto.toFixed(2);
            pintarDevuelta();
        });
        billetesEl.appendChild(boton);
    }

    function pintarDevuelta() {
        recibidoEl.classList.remove('is-invalid');
        devueltaEl.classList.remove('falta');

        if (carrito.length === 0 || recibidoEl.value === '') {
            devueltaEl.textContent = '';
            return;
        }

        const diferencia = (centavos(recibidoEl.value) - centavos(total)) / 100;
        devueltaEl.classList.toggle('falta', diferencia < 0);
        devueltaEl.innerHTML =
            '<span>' + (diferencia < 0 ? 'Faltan' : 'Devuelta') + '</span>' +
            '<span class="cifra">RD$ ' + dinero(Math.abs(diferencia)) + '</span>';
    }

    // Deja el pago como al principio, listo para el próximo cliente
    function limpiarPago() {
        recibidoEl.value = '';
        clienteEl.value = '';
        formas[0].checked = true;

        if (creditoFiscal !== null) {
            creditoFiscal.checked = false;
            rncEl.value = '';
            nombreFiscalEl.value = '';
            pintarCredito();
        }
    }

    // ---------- Confirmar ----------
    async function confirmar() {
        const forma = formaElegida();

        if (forma === 'Efectivo' && faltaDinero()) {
            if (recibidoEl.value === '') {
                devueltaEl.textContent = 'Escribe con cuánto paga el cliente.';
                devueltaEl.classList.add('falta');
            }
            recibidoEl.classList.add('is-invalid');
            recibidoEl.focus();
            return;
        }

        const cliente = clienteElegido();

        if (forma === 'Fiado' && (!cliente || pasaDelLimite(cliente))) {
            if (!cliente) {
                infoFiado.textContent = 'Elige a qué cliente le vas a fiar.';
                infoFiado.classList.add('falta');
            }
            clienteEl.classList.add('is-invalid');
            clienteEl.focus();
            return;
        }

        if (!creditoCompleto()) return;

        // Se desactiva el botón para que un doble clic no registre dos ventas
        btnConfirmar.disabled = true;
        btnConfirmar.textContent = 'Guardando...';

        try {
            const resp = await fetch(urlConfirmar, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': token
                },
                // El precio, el total y la devuelta los calcula el servidor
                body: JSON.stringify({
                    items: carrito.map(function (i) {
                        return { productoId: i.id, cantidad: i.cantidad };
                    }),
                    formaPago: forma,
                    montoRecibido: forma === 'Efectivo' ? Number(recibidoEl.value) : null,
                    clienteId: forma === 'Fiado' ? cliente.id : null,
                    comprobante: conCredito() ? 'CreditoFiscal' : 'Consumo',
                    rncCliente: conCredito() ? rncEl.value : null,
                    nombreFiscal: conCredito() ? nombreFiscalEl.value : null
                })
            });

            const datos = await resp.json();

            if (datos.ok) {
                mostrar('success', 'Venta N.º ' + datos.numero + ' registrada. Total: RD$ ' + dinero(datos.total) + '.' +
                    (forma === 'Fiado' ? ' Fiado a ' + esc(cliente.nombre) + '.' : '') +
                    (datos.devuelta > 0
                        ? '<div class="devuelta-final cifra">Devuelta: RD$ ' + dinero(datos.devuelta) + '</div>'
                        : '') +
                    '<div><a class="alert-link" target="_blank" href="' + esc(datos.facturaUrl) + '">Imprimir factura' +
                    (datos.ncf ? ' ' + esc(datos.ncf) : '') + '</a></div>');
                carrito = [];
                limpiarPago();
                pintarCarrito();
            } else {
                mostrar('danger', '<ul class="mb-0">' +
                    datos.errores.map(function (e) { return '<li>' + esc(e) + '</li>'; }).join('') + '</ul>');
            }

            buscar();   // refresca los stocks que se ven en pantalla
        } catch {
            mostrar('danger', 'No se pudo registrar la venta. Revisa tu conexión o inicia sesión de nuevo.');
        } finally {
            btnConfirmar.textContent = 'Confirmar venta';
            btnConfirmar.disabled = carrito.length === 0;
        }
    }

    // ---------- Arranque ----------
    buscador.addEventListener('input', function () {
        clearTimeout(temporizador);
        temporizador = setTimeout(buscar, 300);
    });

    formas.forEach(function (f) {
        f.addEventListener('change', function () {
            pintarPago();
            if (formaElegida() === 'Fiado') cargarClientes();
        });
    });
    clienteEl.addEventListener('change', function () {
        pintarFiado();
        pintarCredito();
    });
    if (creditoFiscal !== null) creditoFiscal.addEventListener('change', pintarCredito);
    recibidoEl.addEventListener('input', pintarDevuelta);

    btnConfirmar.addEventListener('click', confirmar);

    pintarCarrito();
    buscar();
})();