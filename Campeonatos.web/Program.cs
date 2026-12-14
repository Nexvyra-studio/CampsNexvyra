using Campeonatos.web.Components;
using Campeonatos.web.Data;
using Campeonatos.web.Models;
using Campeonatos.web.Services;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting.WindowsServices;

// Como serviço do Windows, a pasta "atual" é a System32: usa a pasta do próprio sistema
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = WindowsServiceHelpers.IsWindowsService() ? AppContext.BaseDirectory : default
});

// Permite rodar como serviço do Windows (no dotnet run continua tudo igual)
builder.Host.UseWindowsService(o => o.ServiceName = "Campeonatos");

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Banco de dados
builder.Services.AddDbContextFactory<CampeonatoContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Padrao")));

// Login por cookie
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/entrar";
        options.LogoutPath = "/sair";
        options.AccessDeniedPath = "/acesso-negado";
        // Nome novo desde a conta única: os logins antigos (organizador/atleta separados) deixam de valer
        options.Cookie.Name = "Campeonatos.Conta";
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization(options =>
    // Administrador do sistema: só os e-mails em "Administracao:Emails" (appsettings.json)
    options.AddPolicy(AdministracaoService.Politica, politica => politica
        .RequireAuthenticatedUser()
        .RequireAssertion(c => AdministracaoService.EmailAdministrador(builder.Configuration, c.User.FindFirstValue(ClaimTypes.Email)))));
builder.Services.AddCascadingAuthenticationState();

// Serviços da aplicação
builder.Services.AddScoped<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
builder.Services.AddScoped<UsuarioAtual>();
builder.Services.AddScoped<ArbitroService>();
builder.Services.AddScoped<OrganizacaoService>();
builder.Services.AddScoped<AoVivoService>();
builder.Services.AddSingleton<CacheAoVivo>();
builder.Services.AddSingleton<MunicipioService>();
builder.Services.AddScoped<DescobertaService>();
builder.Services.AddScoped<InscricaoService>();
builder.Services.AddScoped<DuplaService>();
builder.Services.AddScoped<ChaveService>();
builder.Services.AddScoped<JogoService>();
builder.Services.AddScoped<ClassificacaoService>();
builder.Services.AddScoped<MataMataService>();
builder.Services.AddScoped<TutorialService>();
builder.Services.AddScoped<AdministracaoService>();

// Atrás de um túnel/hospedagem (Cloudflare, Azure etc.), o sistema fica num proxy.
// Sem isto, o app pensa que o acesso é http em localhost e os formulários falham
// na checagem de segurança (antiforgery). Estes cabeçalhos dizem o endereço e o
// https de verdade que o navegador usou.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    // O proxy (Cloudflare) não é um IP conhecido/local, então liberamos a lista
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

// Precisa vir antes de tudo, para o resto do sistema já enxergar o endereço real
app.UseForwardedHeaders();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

// Conta com um nome só (cadastro antigo): antes de qualquer tela, pede o nome completo.
// Nunca bloqueia telão, placar/tabela do QR, entrar/sair/cadastrar nem arquivos do site.
app.Use(async (contexto, proximo) =>
{
    if (PrecisaCompletarNome(contexto))
    {
        var voltar = contexto.Request.Path + contexto.Request.QueryString;
        contexto.Response.Redirect("/completar-nome?ReturnUrl=" + Uri.EscapeDataString(voltar));
        return;
    }
    await proximo();
});

static bool PrecisaCompletarNome(HttpContext contexto)
{
    if (contexto.User.Identity?.IsAuthenticated != true || !HttpMethods.IsGet(contexto.Request.Method))
        return false;

    var caminho = contexto.Request.Path.Value ?? "/";
    if (caminho.StartsWith("/_") || Path.HasExtension(caminho))
        return false;

    string[] livres = ["/completar-nome", "/sair", "/entrar", "/cadastrar", "/acesso-negado", "/not-found", "/error"];
    if (livres.Any(l => caminho.Equals(l, StringComparison.OrdinalIgnoreCase) || caminho.StartsWith(l + "/", StringComparison.OrdinalIgnoreCase)))
        return false;

    if (caminho.Contains("/telao", StringComparison.OrdinalIgnoreCase) || caminho.Contains("/ao-vivo", StringComparison.OrdinalIgnoreCase))
        return false;

    return !NomeCurto.Completo(contexto.User.FindFirstValue(ClaimTypes.Name));
}
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Sair: apaga o cookie de login e volta para a tela de entrada
app.MapPost("/sair", async (HttpContext contexto) =>
{
    await contexto.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    contexto.Response.Cookies.Delete("tutorial_adiado");
    return Results.Redirect("/entrar");
});

app.Run();
