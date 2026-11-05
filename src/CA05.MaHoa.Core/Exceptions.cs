namespace CA05.MaHoa.Core;

/// <summary>Tệp không đúng định dạng CA05ENC (không phải tệp đã mã hóa, hoặc hỏng phần đầu).</summary>
public sealed class CryptoFormatException : Exception
{
    public CryptoFormatException(string message) : base(message) { }
}

/// <summary>Xác thực thất bại: sai mật khẩu hoặc tệp bị sửa đổi/hỏng.</summary>
public sealed class CryptoAuthException : Exception
{
    public CryptoAuthException(string message) : base(message) { }
}
