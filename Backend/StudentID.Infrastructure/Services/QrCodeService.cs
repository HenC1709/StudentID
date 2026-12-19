using Microsoft.Extensions.Configuration;
using QRCoder;
using StudentID.Core.Interfaces;

namespace StudentID.Infrastructure.Services;

public sealed class QrCodeService(IConfiguration configuration) : IQrCodeService
{
    public string BuildVerificationUrl(string verificationToken)
    {
        var baseUrl = configuration["Frontend:BaseUrl"]?.Trim();
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new InvalidOperationException("Configuration key 'Frontend:BaseUrl' is required to generate verification QR codes.");
        }

        return $"{baseUrl.TrimEnd('/')}/verify/{Uri.EscapeDataString(verificationToken)}";
    }

    public byte[] GeneratePng(string verificationToken, int pixelsPerModule = 10)
    {
        var url = BuildVerificationUrl(verificationToken);
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
        var pngQr = new PngByteQRCode(data);
        return pngQr.GetGraphic(pixelsPerModule);
    }

    public string GenerateSvg(string verificationToken, int pixelsPerModule = 6)
    {
        var url = BuildVerificationUrl(verificationToken);
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
        var svgQr = new SvgQRCode(data);
        return svgQr.GetGraphic(pixelsPerModule);
    }
}
