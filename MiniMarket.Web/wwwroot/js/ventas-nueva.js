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

    let carrito = [];   // cada ítem: { id, nombre, precio, stock, cantidad }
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
    }

    // ---------- Buscador ----------
    async function buscar() {
        const q = buscador.value.trim();
        try {
            const resp = await fetch(urlBuscar + '?q=' + encodeURIComponent(q));
            if (!resp.ok) throw new Error();
            pintarResultados(await resp.json());
        } catch {
            resultados.innerHTML =
                '<tr><td colspan="4" class="text-danger">No se pudo buscar. Recarga la página.</td></tr>';
        }
    }

    function pintarResultados(productos) {
        if (productos.length === 0) {
            resultados.innerHTML = '<tr><td colspan="4" class="text-muted">No hay registros.</td></tr>';
            return;
        }

        resultados.innerHTML = '';

        productos.forEach(function (p) {
            const agotado = p.stockActual <= 0;
            const fila = document.createElement('tr');

            fila.innerHTML =
                '<td>' + esc(p.nombre) +
                (p.codigo ? '<br><small class="text-muted">' + esc(p.codigo) + '</small>' : '') + '</td>' +
                '<td class="text-end">' + dinero(p.precioVenta) + '</td>' +
                '<td class="text-end">' + p.stockActual + '</td>' +
                '<td class="text-end"></td>';

            const boton = document.createElement('button');
            boton.type = 'button';
            boton.className = 'btn btn-sm btn-outline-primary';
            boton.textContent = agotado ? 'Agotado' : 'Agregar';
            boton.disabled = agotado;
            boton.addEventListener('click', function () { agregar(p); });

            fila.lastElementChild.appendChild(boton);
            resultados.appendChild(fila);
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

        pintarCarrito();
    }

    function pintarCarrito() {
        cuerpoCarrito.innerHTML = '';
        let total = 0;

        if (carrito.length === 0) {
            cuerpoCarrito.innerHTML =
                '<tr><td colspan="4" class="text-muted p-3">El carrito está vacío.</td></tr>';
        }

        carrito.forEach(function (item) {
            const subtotal = item.precio * item.cantidad;
            total += subtotal;

            const fila = document.createElement('tr');
            fila.innerHTML =
                '<td>' + esc(item.nombre) +
                '<br><small class="text-muted">' + dinero(item.precio) + ' c/u</small></td>' +
                '<td><input type="number" min="1" max="' + item.stock + '" value="' + item.cantidad +
                '" class="form-control form-control-sm"></td>' +
                '<td class="text-end">' + dinero(subtotal) + '</td>' +
                '<td class="text-end"><button type="button" class="btn btn-sm btn-outline-danger" title="Quitar">&times;</button></td>';

            fila.querySelector('input').addEventListener('change', function (e) {
                let valor = parseInt(e.target.value, 10);
                if (isNaN(valor) || valor < 1) valor = 1;
                if (valor > item.stock) {
                    valor = item.stock;
                    mostrar('warning', 'Solo hay ' + item.stock + ' unidades de "' + esc(item.nombre) + '".');
                }
                item.cantidad = valor;
                pintarCarrito();
            });

            fila.querySelector('button').addEventListener('click', function () {
                carrito = carrito.filter(function (i) { return i.id !== item.id; });
                pintarCarrito();
            });

            cuerpoCarrito.appendChild(fila);
        });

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