using QRCoder;

namespace Campeonatos.web.Services;

// Gera o QR code como SVG (texto), sem internet e sem serviço de terceiros.
// Pacote NuGet: QRCoder (licença MIT).
public static class QrCodeService
{
    public static string GerarSvg(string texto)
    {
        using var gerador = new QRCodeGenerator();
        using var dados = gerador.CreateQrCode(texto, QRCodeGenerator.ECCLevel.M);
        var svg = new SvgQRCode(dados);

        // ViewBox: o tamanho final fica por conta do CSS
        return svg.GetGraphic(8, "#0A1A3A", "#FFFFFF", true, SvgQRCode.SizingMode.ViewBoxAttribute);
    }
}
