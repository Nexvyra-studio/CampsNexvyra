using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace Campeonatos.web.Services;

// Devolve o Codigo do usuário logado (lido do cookie de login), ou null se ninguém estiver logado.
// Serve para tudo: organizar, se inscrever e apitar usam a mesma conta.
public class UsuarioAtual
{
    private readonly AuthenticationStateProvider _autenticacao;

    public UsuarioAtual(AuthenticationStateProvider autenticacao)
    {
        _autenticacao = autenticacao;
    }

    public async Task<int?> ObterCodigoAsync()
    {
        var estado = await _autenticacao.GetAuthenticationStateAsync();
        var valor = estado.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(valor, out var codigo) ? codigo : null;
    }
}
