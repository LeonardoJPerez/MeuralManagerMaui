using System.Security.Cryptography;
using System.Text;

namespace MeuralManager.Infrastructure.Services;

public static class HomepageToken
{
    public const string SettingKey = "HomepageApiTokenHash";

    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
