using System.Security.Cryptography;

namespace SecureFileEncryption.API.Services;

public class EncryptionService
{
    
    private readonly byte[] _key;

    public EncryptionService(IConfiguration configuration)
    {
          var key =
        Environment.GetEnvironmentVariable("AES_KEY");

        if (string.IsNullOrEmpty(key))
        {
            throw new Exception("AES_KEY not found.");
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

        inputStream.Read(iv, 0, iv.Length);

        aes.Key = _key;
        aes.IV = iv;

        using CryptoStream cryptoStream =  new CryptoStream(inputStream, aes.CreateDecryptor(),
        CryptoStreamMode.Read);
        
        using FileStream outputStream = new FileStream(outputFile, FileMode.Create);

        cryptoStream.CopyTo(outputStream);
    }

}
