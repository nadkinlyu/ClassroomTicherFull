using System.Text;
using Microsoft.AspNetCore.DataProtection;

namespace SmartUniversity.Elibrary.Api.Services.Security;

public interface ICredentialProtector
{
    string Protect(string plaintext);
    string Unprotect(string protectedData);
    string ProtectBytes(byte[] data);
    byte[] UnprotectBytes(string protectedData);
}

public sealed class CredentialProtector : ICredentialProtector
{
    private readonly IDataProtector _protector;

    public CredentialProtector(IDataProtectionProvider provider)
        => _protector = provider.CreateProtector("SmartUniversity.Elibrary.Credentials.v1");

    public string Protect(string plaintext)
        => _protector.Protect(plaintext);

    public string Unprotect(string protectedData)
        => _protector.Unprotect(protectedData);

    public string ProtectBytes(byte[] data)
        => _protector.Protect(Convert.ToBase64String(data));

    public byte[] UnprotectBytes(string protectedData)
        => Convert.FromBase64String(_protector.Unprotect(protectedData));
}
