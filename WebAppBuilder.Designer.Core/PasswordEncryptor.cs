using System.Security.Cryptography;
using System.Text;

namespace WebAppBuilder.Designer.Core
{
    public interface IPasswordEncryptor
    {
        string Decrypt(string encripted);
        string Encrypt(string password);
    }

    public class PasswordEncryptor : IPasswordEncryptor
    {
        private readonly string _key = "PzHjzyXjLKrxz+K4X03ax6JdM/KYhzaRh72rnrFsUoU=";

        public string Decrypt(string encripted)
        {
            var aes = Aes.Create();
            aes.Key = Convert.FromBase64String(_key);

            var bytes = Convert.FromBase64String(encripted);
            return Encoding.Unicode.GetString(aes.DecryptCbc(bytes.Skip(aes.BlockSize / 8).ToArray(), bytes.Take(aes.BlockSize / 8).ToArray()));
        }

        public string Encrypt(string password)
        {
            var aes = Aes.Create();
            aes.Key = Convert.FromBase64String(_key);
            aes.GenerateIV();

            var passwordBytes = Encoding.Unicode.GetBytes(password);
            return Convert.ToBase64String(aes.IV.Concat(aes.EncryptCbc(passwordBytes, aes.IV)).ToArray());
        }
    }
}
