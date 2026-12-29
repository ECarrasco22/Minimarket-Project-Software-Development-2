// Modo claro u oscuro. Este archivo va en el <head>, antes de los estilos,
// para que la página nunca aparezca en claro un instante antes de oscurecerse.
(function () {
    const CLAVE = 'tema';
    const equipo = window.matchMedia('(prefers-color-scheme: dark)');

    // El navegador puede tener bloqueado el almacenamiento: entonces manda el equipo
    function leer() {
        try { return localStorage.getItem(CLAVE); } catch { return null; }
    }

    function guardar(tema) {
        try { localStorage.setItem(CLAVE, tema); } catch { /* se usa solo en esta página */ }
    }

    function aplicar(tema) {
        document.documentElement.setAttribute('data-bs-theme', tema);
        nombrarBoton();
    }

    // Lo que eligió la persona. Si nunca ha elegido, lo que use su equipo
    function actual() {
        const guardado = leer();
        if (guardado === 'dark' || guardado === 'light') return guardado;
        return equipo.matches ? 'dark' : 'light';
    }

    function nombrarBoton() {
        const boton = document.getElementById('cambiarTema');
        if (!boton) return;
        const oscuro = document.documentElement.getAttribute('data-bs-theme') === 'dark';
        const texto = oscuro ? 'Cambiar a modo claro' : 'Cambiar a modo oscuro';
        boton.setAttribute('aria-label', texto);
        boton.title = texto;
    }

    aplicar(actual());

    document.addEventListener('DOMContentLoaded', function () {
        nombrarBoton();
        document.getElementById('cambiarTema')?.addEventListener('click', function () {
            const nuevo = document.documentElement.getAttribute('data-bs-theme') === 'dark' ? 'light' : 'dark';
            guardar(nuevo);
            aplicar(nuevo);
        });
    });

    // Si cambia el equipo, o cambias el modo en otra pestaña, esta página se actualiza sola
    equipo.addEventListener('change', function () { aplicar(actual()); });
    window.addEventListener('storage', function () { aplicar(actual()); });
})();