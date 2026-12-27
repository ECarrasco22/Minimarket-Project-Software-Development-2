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

    const modalProducto = new bootstrap.Modal(document.getElementById('modalProducto'));
    const errorProducto = document.getElementById('errorProducto');
    const btnCrearProducto = document.getElementById('btnCrearProducto');

    let carrito = [];   // cada ítem: { id, nombre, costo, cantidad }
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
            const fila = document.createElement('tr');
            fila.innerHTML =
                '<td>' + esc(p.nombre) +
                (p.codigo ? '<br><small class="text-muted">' + esc(p.codigo) + '</small>' : '') + '</td>' +
                '<td class="text-end">' + dinero(p.costoCompra) + '</td>' +
                '<td class="text-end">' + p.stockActual + '</td>' +
                '<td class="text-end"></td>';

            const boton = document.createElement('button');
            boton.type = 'button';
            boton.className = 'btn btn-sm btn-outline-primary';
            boton.textContent = 'Agregar';
            boton.addEventListener('click', function () { agregar(p.id, p.nombre, p.costoCompra); });

            fila.lastElementChild.appendChild(boton);
            resultados.appendChild(fila);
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

        pintarCarrito();
    }

    function pintarCarrito() {
        cuerpoCarrito.innerHTML = '';
        let total = 0;

        if (carrito.length === 0) {
            cuerpoCarrito.innerHTML =
                '<tr><td colspan="5" class="text-muted p-3">No hay productos en la compra.</td></tr>';
        }

        carrito.forEach(function (item) {
            const subtotal = item.costo * item.cantidad;
            total += subtotal;

            const fila = document.createElement('tr');
            fila.innerHTML =
                '<td>' + esc(item.nombre) + '</td>' +
                '<td><input type="number" min="1" value="' + item.cantidad +
                '" class="form-control form-control-sm inp-cantidad"></td>' +
                '<td><input type="number" min="0.01" step="0.01" value="' + item.costo +
                '" class="form-control form-control-sm inp-costo"></td>' +
                '<td class="text-end">' + dinero(subtotal) + '</td>' +
                '<td class="text-end"><button type="button" class="btn btn-sm btn-outline-danger" title="Quitar">&times;</button></td>';

            fila.querySelector('.inp-cantidad').addEventListener('change', function (e) {
                let valor = parseInt(e.target.value, 10);
                if (isNaN(valor) || valor < 1) valor = 1;
                item.cantidad = valor;
                pintarCarrito();
            });

            fila.querySelector('.inp-costo').addEventListener('change', function (e) {
                const valor = parseFloat(e.target.value);
                if (isNaN(valor) || valor <= 0) {
                    alerta(mensaje, 'warning', 'El costo debe ser mayor que 0.');
                } else {
                    item.costo = valor;
                }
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