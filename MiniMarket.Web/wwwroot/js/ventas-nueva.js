(function () {
    const pos = document.getElementById('pos');
    const urlBuscar = pos.dataset.buscarUrl;
    const urlConfirmar = pos.dataset.confirmarUrl;
    const token = document.querySelector('#tokenForm input[name="__RequestVerificationToken"]').value;

    const buscador = document.getElementById('buscador');
    const resultados = document.getElementById('resultados');
    const cuerpoCarrito = document.getElementById('carrito');
    const totalEl = document.getElementById('total');
    const btnConfirmar = document.getElementById('btnConfirmar');
    const mensaje = document.getElementById('mensaje');
    const verCarrito = document.getElementById('verCarrito');

    let carrito = [];     // cada ítem: { id, nombre, precio, stock, cantidad }
    let productos = [];   // la última lista que devolvió el buscador
    let temporizador = null;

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
        let total = 0;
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
    }

    // ---------- Confirmar ----------
    async function confirmar() {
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
                // Solo se envían el producto y la cantidad. El precio lo pone el servidor
                body: JSON.stringify(carrito.map(function (i) {
                    return { productoId: i.id, cantidad: i.cantidad };
                }))
            });

            const datos = await resp.json();

            if (datos.ok) {
                mostrar('success', 'Venta N.º ' + datos.numero + ' registrada. Total: ' + dinero(datos.total) + '.');
                carrito = [];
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

    btnConfirmar.addEventListener('click', confirmar);

    pintarCarrito();
    buscar();
})();