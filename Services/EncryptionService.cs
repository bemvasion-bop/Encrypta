using System.Security.Cryptography;

namespace SecureFileEncryption.API.Services;

public class EncryptionService
{
    
    private readonly byte[] _key;

    public EncryptionService(IConfiguration configuration)
    {
        string? key = null;

        // Priority 1: Environment Variable
        key = Environment.GetEnvironmentVariable("AES_KEY");

        // Priority 2: Secrets/encryption.key
        if (string.IsNullOrEmpty(key))
        {
            var secretFilePath = Path.Combine(AppContext.BaseDirectory, "Secrets", "encryption.key");
            
            if (File.Exists(secretFilePath))
            {
                key = File.ReadAllText(secretFilePath).Trim();
            }
        }

        // Validation
        if (string.IsNullOrEmpty(key))
        {
            throw new Exception("AES_KEY not found. The application requires an AES encryption key to be configured. " +
                "Please set the AES_KEY environment variable or create a Secrets/encryption.key file.");
        }

        _key = Convert.FromBase64String(key);
    }

    public void EncryptFile (string inputFile, string outputFile)
    {
        using Aes aes = Aes.Create();

        aes.Key = _key;
        aes.GenerateIV();

        using FileStream outputStream = new FileStream(outputFile, FileMode.Create);

        outputStream.Write(aes.IV, 0, aes.IV.Length);

        using CryptoStream cryptoStream = 
                new CryptoStream(outputStream, aes.CreateEncryptor(), CryptoStreamMode.Write);

        using FileStream inputStream = 
            new FileStream(inputFile, FileMode.Open);

        inputStream.CopyTo(cryptoStream);
    }


    public void DecryptFile(string inputFile, string outputFile)
    {
        
        using FileStream inputStream = new FileStream(inputFile, FileMode.Open);

        using Aes aes =  Aes.Create();

        byte[] iv = new byte[16];

        inputStream.ReadExactly(iv);

        aes.Key = _key;
        aes.IV = iv;

        using CryptoStream cryptoStream =  new CryptoStream(inputStream, aes.CreateDecryptor(),
        CryptoStreamMode.Read);
        
        using FileStream outputStream = new FileStream(outputFile, FileMode.Create);

        cryptoStream.CopyTo(outputStream);
    }

}
