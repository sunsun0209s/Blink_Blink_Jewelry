using BlinkBlink.Domain.Interfaces;

namespace BlinkBlink.Application.Common.Transactions;

/// <summary>
/// Triển khai mặc định không thực hiện thao tác giao dịch (dùng khi kiểm thử đơn vị với Fake Repository).
/// </summary>
public sealed class NullUnitOfWork : IUnitOfWork
{
    public static readonly NullUnitOfWork Instance = new();

    private NullUnitOfWork()
    {
    }

    public void BeginTransaction()
    {
    }

    public void Commit()
    {
    }

    public void Rollback()
    {
    }
}
