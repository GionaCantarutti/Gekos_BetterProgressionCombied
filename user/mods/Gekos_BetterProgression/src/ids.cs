using System.Security.Cryptography;
using System.Text;

namespace GekosBetterProgression;

public static class Ids
{
    /// <summary>An ID that's unique for every text and stays the same between server restarts</summary>
    public static string From(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)), 0, 12).ToLowerInvariant();
}
