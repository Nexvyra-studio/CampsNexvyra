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
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting.WindowsServices;
using System.Net.NetworkInformation;
using System.Net.Sockets;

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
builder.Services.AddSingleton<FotoService>();
builder.Services.AddScoped<ArenaService>();
builder.Services.AddScoped<PerfilService>();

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

// Fotos das arenas: ficam fora da pasta do sistema (C:\CampeonatosArquivos\fotos) e são só leitura aqui.
// Nomes aleatórios e sem lista de pasta; se a pasta não puder ser usada, o resto do sistema funciona normal.
var fotos = app.Services.GetRequiredService<FotoService>();
if (fotos.Problema is null)
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(fotos.PastaFotos),
        RequestPath = "/fotos",
        OnPrepareResponse = c =>
        {
            // O nome muda quando a foto muda: pode guardar no celular por 1 ano
            c.Context.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
            c.Context.Response.Headers.XContentTypeOptions = "nosniff";
        }
    });
}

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

// Depois de trocar o nome no perfil: renova o login com os dados do banco (o nome fica no cookie).
// Não recebe nada de fora e sempre volta para /perfil.
app.MapGet("/conta/renovar", async (HttpContext contexto, IDbContextFactory<CampeonatoContext> dbFactory) =>
{
    if (!int.TryParse(contexto.User.FindFirstValue(ClaimTypes.NameIdentifier), out var codigo))
        return Results.Redirect("/entrar");

    await using var db = await dbFactory.CreateDbContextAsync();
    var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Codigo == codigo);
    if (usuario is null)
        return Results.Redirect("/entrar");

    var atual = await contexto.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    await LoginHelper.EntrarAsync(contexto, usuario, atual.Properties?.IsPersistent ?? false);
    return Results.Redirect("/perfil");
}).RequireAuthorization();

// Só no desenvolvimento: mostra no console o endereço para abrir no celular (o IP do PC pode mudar)
if (app.Environment.IsDevelopment())
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        var portas = app.Urls
            .Where(u => u.Contains("0.0.0.0") || u.Contains("[::]") || u.Contains("*") || u.Contains("+"))
            .Select(u => new Uri(u.Replace("*", "0.0.0.0").Replace("+", "0.0.0.0")).Port)
            .Distinct()
            .ToList();
        if (portas.Count == 0)
        {
            app.Logger.LogWarning("CELULAR: este perfil só abre no próprio PC. Escolha o perfil \"Celular\" no botão ▶ do Visual Studio.");
            return;
        }

        var ips = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Select(a => a.Address)
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !a.ToString().StartsWith("169.254."))
            .Select(a => a.ToString())
            .Distinct();
        foreach (var ip in ips)
            foreach (var porta in portas)
                app.Logger.LogWarning("CELULAR (mesmo Wi-Fi): http://{Ip}:{Porta}", ip, porta);
    });
}

app.Run();
