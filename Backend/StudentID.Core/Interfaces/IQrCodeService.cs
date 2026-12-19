namespace StudentID.Core.Interfaces;

public interface IQrCodeService
{
    string BuildVerificationUrl(string verificationToken);
    byte[] GeneratePng(string verificationToken, int pixelsPerModule = 10);
    string GenerateSvg(string verificationToken, int pixelsPerModule = 6);
}
