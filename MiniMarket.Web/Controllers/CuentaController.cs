using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Application.Interfaces;
using MiniMarket.Application.Models;
using MiniMarket.Infrastructure.Identity;
using MiniMarket.Web.Models;

namespace MiniMarket.Web.Controllers;

[AllowAnonymous]
public class CuentaController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IRegistroTiendaService _registro;

    public CuentaController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        IRegistroTiendaService registro)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _registro = registro;
    }

    // ==========================================
    // LOGIN
    // ==========================================

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var usuario = await _userManager.FindByEmailAsync(model.Correo);

        if (usuario == null || !usuario.Activo)
        {
            ModelState.AddModelError(string.Empty, "Correo o contraseña incorrectos.");
            return View(model);
        }

        var resultado = await _signInManager.PasswordSignInAsync(
            usuario, model.Password, model.Recordarme, lockoutOnFailure: false);

        if (resultado.Succeeded)
        {
            if (Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("Index", "Home");
        }

        ModelState.AddModelError(string.Empty, "Correo o contraseña incorrectos.");
        return View(model);
    }

    // ==========================================
    // REGISTRO DE TIENDA
    // ==========================================

    [HttpGet]
    public IActionResult Registro()
    {
        return View(new RegistroTiendaViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Registro(RegistroTiendaViewModel model)
    {
        // 1. Validar el formulario
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        // 2. Convertir el ViewModel en DTO
        var dto = new RegistroTiendaDto
        {
            NombreTienda = model.NombreTienda,
            Direccion = model.Direccion,
            Telefono = model.Telefono,
            NombreAdmin = model.NombreAdmin,
            Correo = model.Correo,
            Password = model.Password
        };

        // 3. Ejecutar el servicio de registro
        var resultado = await _registro.RegistrarAsync(dto);

        // 4. Comprobar si hubo errores
        if (!resultado.Exitoso)
        {
            foreach (var error in resultado.Errores)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        // 5. Buscar al usuario recién creado
        var usuario = await _userManager.FindByEmailAsync(model.Correo);

        // 6. Iniciar sesión
        await _signInManager.SignInAsync(usuario!, isPersistent: false);

        // 7. Redireccionar al Home
        return RedirectToAction("Index", "Home");
    }

    // ==========================================
    // LOGOUT Y ACCESO DENEGADO
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult AccesoDenegado() => View();
}