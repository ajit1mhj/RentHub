using QRCoder;

namespace RentHub.Api.Services;

public class AssetQrCodeService
{
    private readonly string _frontendBaseUrl;

    public AssetQrCodeService(IConfiguration configuration)
    {
        _frontendBaseUrl = configuration["Frontend:BaseUrl"]
            ?? throw new InvalidOperationException(
                "Frontend base URL is missing.");
    }

    public byte[] Generate(Guid assetId)
    {
        var assetUrl =
            $"{_frontendBaseUrl.TrimEnd('/')}/assets/{assetId}";

        using var generator = new QRCodeGenerator();

        using var qrCodeData = generator.CreateQrCode(
            assetUrl,
            QRCodeGenerator.ECCLevel.Q);

        using var qrCode = new PngByteQRCode(qrCodeData);

        return qrCode.GetGraphic(10);
    }
}