(function () {
    const pos = document.getElementById('pos');
    const urlBuscar = pos.dataset.buscarUrl;
    const urlConfirmar = pos.dataset.confirmarUrl;
    const urlCrearProducto = pos.dataset.crearProductoUrl;
    const token = document.querySelector('#tokenForm input[name="__RequestVerificationToken"]').value;

    const selSuplidor = document.getElementById('suplidor');
    const grupoNombre = document.getElementById('grupoNombreSuplidor');
    const inputNombre = document.getElementById('nombreSuplidor');

    const buscador = document.getElementById('buscador');
    const resultados = document.getElementById('resultados');
    const cuerpoCarrito = document.getElementById('carrito');
    const totalEl = document.getElementById('total');
    const btnConfirmar = document.getElementById('btnConfirmar');
    const mensaje = document.getElementById('mensaje');
    const verCarrito = document.getElementById('verCarrito');

    const modalProducto = new bootstrap.Modal(document.getElementById('modalProducto'));
    const errorProducto = document.getElementById('errorProducto');
    const btnCrearProducto = document.getElementById('btnCrearProducto');

    let carrito = [];     // cada ítem: { id, nombre, costo, cantidad }
    let productos = [];   // la última lista que devolvió el buscador
    let temporizador = null;

    // ---------- Ayudas ----------
    function dinero(n) {
        return Number(n).toLocaleString('es-DO', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    }

    function esc(texto) {
        return String(texto ?? '').replace(/[&<>"']/g, function (c) {
            return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
        });
    }

    function alerta(contenedor, tipo, html) {
        contenedor.innerHTML =
            '<div class="alert alert-' + tipo + ' alert-dismissible fade show" role="alert">' + html +
            '<button type="button" class="btn-close" data-bs-dismiss="alert" aria-label="Cerrar"></button></div>';
        // Si la página está bajada, sube hasta donde se vea el mensaje
        contenedor.scrollIntoView({ block: 'nearest' });
    }

    function listaErrores(errores) {
        return '<ul class="mb-0">' + errores.map(function (e) { return '<li>' + esc(e) + '</li>'; }).join('') + '</ul>';
    }

    // ---------- Suplidor ----------
    function actualizarSuplidor() {
        const otro = selSuplidor.value === '';
        grupoNombre.classList.toggle('d-none', !otro);
        if (!otro) inputNombre.value = '';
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

    // Dibuja una tarjeta por producto. Tocar la tarjeta lo agrega a la compra.
    // A diferencia de la venta, un producto sin stock sí se puede comprar
    function pintarResultados() {
        if (productos.length === 0) {
            resultados.innerHTML =
                '<p class="text-muted">Ningún producto coincide. Prueba con otro nombre o usa "Producto nuevo".</p>';
            return;
        }

        resultados.innerHTML = '';

        productos.forEach(function (p) {
            const enCarrito = carrito.find(function (i) { return i.id === p.id; });

            const tarjeta = document.createElement('button');
            tarjeta.type = 'button';
            tarjeta.className = 'producto' + (enCarrito ? ' en-carrito' : '');
            tarjeta.dataset.id = p.id;

            tarjeta.innerHTML =
                '<span class="producto-nombre">' + esc(p.nombre) + '</span>' +
                (p.codigo ? '<span class="producto-codigo">' + esc(p.codigo) + '</span>' : '') +
                '<span class="producto-precio cifra">' + dinero(p.costoCompra) + '</span>' +
                '<span class="producto-pie"><span>Stock: ' + p.stockActual + '</span>' +
                (enCarrito ? '<span class="agregado">' + enCarrito.cantidad + ' en compra</span>' : '') +
                '</span>';

            tarjeta.addEventListener('click', function () { agregar(p.id, p.nombre, p.costoCompra); });
            resultados.appendChild(tarjeta);
        });
    }

    // ---------- Carrito ----------
    function agregar(id, nombre, costo) {
        const existente = carrito.find(function (i) { return i.id === id; });

        if (existente) {
            existente.cantidad++;
        } else {
            carrito.push({ id: id, nombre: nombre, costo: costo, cantidad: 1 });
        }

        actualizar();

        // Al redibujar se pierde el foco: se devuelve a la misma tarjeta
        const tarjeta = resultados.querySelector('[data-id="' + id + '"]');
        if (tarjeta) tarjeta.focus({ preventScroll: true });
    }

    function cambiarCantidad(item, valor) {
        item.cantidad = isNaN(valor) || valor < 1 ? 1 : valor;
        actualizar();
    }

    // Al redibujar se pierde el foco del teclado: se devuelve al botón que se usó
    function enfocar(id, selector) {
        const linea = cuerpoCarrito.querySelector('[data-id="' + id + '"]');
        const boton = linea.querySelector(selector + ':not(:disabled)')
            ?? linea.querySelector('.cantidad button:not(:disabled)');
        if (boton) boton.focus({ preventScroll: true });
    }

    // Redibuja las dos partes: la compra y las tarjetas (que dicen cuántos llevas)
    function actualizar() {
        pintarCarrito();
        pintarResultados();
    }

    function pintarCarrito() {
        cuerpoCarrito.innerHTML = '';
        let total = 0;
        let articulos = 0;

        if (carrito.length === 0) {
            cuerpoCarrito.innerHTML =
                '<p class="text-muted mb-2">Toca un producto para agregarlo.</p>';
        }

        carrito.forEach(function (item) {
            const subtotal = item.costo * item.cantidad;
            total += subtotal;
            articulos += item.cantidad;

            const linea = document.createElement('div');
            linea.className = 'linea';
            linea.dataset.id = item.id;
            linea.innerHTML =
                '<div class="linea-nombre">' + esc(item.nombre) + '</div>' +
                '<div class="linea-subtotal cifra">' + dinero(subtotal) + '</div>' +
                '<div class="linea-controles">' +
                '<div class="cantidad">' +
                '<button type="button" class="menos" aria-label="Quitar uno"' +
                (item.cantidad === 1 ? ' disabled' : '') + '>&minus;</button>' +
                '<input type="number" min="1" value="' + item.cantidad +
                '" class="inp-cantidad" aria-label="Cantidad de ' + esc(item.nombre) + '">' +
                '<button type="button" class="mas" aria-label="Agregar uno">+</button></div>' +
                '<label class="linea-costo">Costo <input type="number" min="0.01" step="0.01" value="' + item.costo +
                '" class="form-control inp-costo"></label>' +
                '<button type="button" class="quitar" title="Quitar" aria-label="Quitar ' +
                esc(item.nombre) + '">&times;</button></div>';

            linea.querySelector('.menos').addEventListener('click', function () {
                cambiarCantidad(item, item.cantidad - 1);
                enfocar(item.id, '.menos');
            });
            linea.querySelector('.mas').addEventListener('click', function () {
                cambiarCantidad(item, item.cantidad + 1);
                enfocar(item.id, '.mas');
            });
            linea.querySelector('.inp-cantidad').addEventListener('change', function (e) {
                cambiarCantidad(item, parseInt(e.target.value, 10));
            });

            linea.querySelector('.inp-costo').addEventListener('change', function (e) {
                const valor = parseFloat(e.target.value);
                if (isNaN(valor) || valor <= 0) {
                    alerta(mensaje, 'warning', 'El costo debe ser mayor que 0.');
                } else {
                    item.costo = valor;
                }
                actualizar();
            });

            linea.querySelector('.quitar').addEventListener('click', function () {
                carrito = carrito.filter(function (i) { return i.id !== item.id; });
                actualizar();
            });

            cuerpoCarrito.appendChild(linea);
        });

        // Enlace que solo se ve en el celular, junto al total
        verCarrito.hidden = carrito.length === 0;
        verCarrito.textContent = 'Ver compra (' + articulos + ')';

        totalEl.textContent = dinero(total);
        btnConfirmar.disabled = carrito.length === 0;
    }

    // ---------- Producto nuevo ----------
    function abrirProductoNuevo() {
        errorProducto.innerHTML = '';
        ['npCodigo', 'npNombre', 'npPrecio', 'npCosto'].forEach(function (id) {
            document.getElementById(id).value = '';
        });
        modalProducto.show();
    }

    async function crearProducto() {
        const datos = {
            codigo: document.getElementById('npCodigo').value.trim() || null,
            nombre: document.getElementById('npNombre').value.trim(),
            precioVenta: parseFloat(document.getElementById('npPrecio').value),
            costoCompra: parseFloat(document.getElementById('npCosto').value),
            stockInicial: 0,
            stockMinimo: 5
        };

        if (!datos.nombre || isNaN(datos.precioVenta) || isNaN(datos.costoCompra)) {
            alerta(errorProducto, 'danger', 'Completa el nombre, el precio de venta y el costo.');
            return;
        }

        btnCrearProducto.disabled = true;

        try {
            const resp = await fetch(urlCrearProducto, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': token
                },
                body: JSON.stringify(datos)
            });

            const resultado = await resp.json();

            if (resultado.ok) {
                agregar(resultado.id, datos.nombre, datos.costoCompra);
                modalProducto.hide();
                buscar();
            } else {
                alerta(errorProducto, 'danger', listaErrores(resultado.errores));
            }
        } catch {
            alerta(errorProducto, 'danger', 'No se pudo crear el producto. Inicia sesión de nuevo.');
        } finally {
            btnCrearProducto.disabled = false;
        }
    }

    // ---------- Confirmar ----------
    async function confirmar() {
        if (selSuplidor.value === '' && inputNombre.value.trim() === '') {
            alerta(mensaje, 'warning', 'Selecciona un suplidor o escribe su nombre.');
            return;
        }

        // Se desactiva el botón para que un doble clic no registre dos compras
        btnConfirmar.disabled = true;
        btnConfirmar.textContent = 'Guardando...';

        try {
            const resp = await fetch(urlConfirmar, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': token
                },
                body: JSON.stringify({
                    suplidorId: selSuplidor.value === '' ? null : parseInt(selSuplidor.value, 10),
                    nombreSuplidor: inputNombre.value.trim(),
                    items: carrito.map(function (i) {
                        return { productoId: i.id, cantidad: i.cantidad, costoUnitario: i.costo };
                    })
                })
            });

            const datos = await resp.json();

            if (datos.ok) {
                alerta(mensaje, 'success',
                    'Compra N.º ' + datos.numero + ' registrada. Total: ' + dinero(datos.total) + '.');
                carrito = [];
                pintarCarrito();
            } else {
                alerta(mensaje, 'danger', listaErrores(datos.errores));
            }

            buscar();   // refresca los stocks que se ven en pantalla
        } catch {
            alerta(mensaje, 'danger', 'No se pudo registrar la compra. Revisa tu conexión o inicia sesión de nuevo.');
        } finally {
            btnConfirmar.textContent = 'Confirmar compra';
            btnConfirmar.disabled = carrito.length === 0;
        }
    }

    // ---------- Arranque ----------
    selSuplidor.addEventListener('change', actualizarSuplidor);

    buscador.addEventListener('input', function () {
        clearTimeout(temporizador);
        temporizador = setTimeout(buscar, 300);
    });

    document.getElementById('btnNuevoProducto').addEventListener('click', abrirProductoNuevo);
    btnCrearProducto.addEventListener('click', crearProducto);
    btnConfirmar.addEventListener('click', confirmar);

    actualizarSuplidor();
    pintarCarrito();
    buscar();
})();