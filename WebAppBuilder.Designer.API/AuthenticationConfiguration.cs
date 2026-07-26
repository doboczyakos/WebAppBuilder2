using System.Security.Cryptography.X509Certificates;

namespace WebAppBuilder.Designer.API
{
    public class AuthenticationConfiguration
    {
        public string? CertificatePath { get; set; }

        public string? CertificatePassword { get; set; }

        public TimeSpan Expiration { get; set; } = TimeSpan.FromHours(1);

        internal X509Certificate2 OpenCertificate(X509FindType findType = X509FindType.FindByThumbprint, bool validOnly = false)
        {
            if (string.IsNullOrWhiteSpace(CertificatePath))
                throw new InvalidOperationException($"{nameof(AuthenticationConfiguration)}.{nameof(CertificatePath)} is required.");

            var certificatePathParts = CertificatePath.Split('/') ?? [];
            if (certificatePathParts.Length == 3 && Enum.TryParse<StoreName>(certificatePathParts[1], out var storeName) && Enum.TryParse<StoreLocation>(certificatePathParts[0], out var storeLocation))
            {
                using (var store = new X509Store(storeName, storeLocation))
                {
                    store.Open(OpenFlags.ReadOnly);
                    var cert = store.Certificates.Find(findType, certificatePathParts[2], validOnly).OfType<X509Certificate2>().SingleOrDefault();
                    if (cert == null)
                        throw new InvalidOperationException($"Certificate not found. StoreLocation: {storeLocation}  StoreName: {storeName}  {findType.ToString().Replace("FindBy", "")}: {certificatePathParts[2]}");
                    return cert;
                }
            }
            else if (File.Exists(CertificatePath))
            {
                return string.IsNullOrWhiteSpace(CertificatePassword) ? new X509Certificate2(CertificatePath) : new X509Certificate2(CertificatePath, CertificatePassword);
            }

            throw new InvalidOperationException($"Certificate not found: {CertificatePath}");
        }
    }
}
