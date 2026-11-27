using System;
using BlinkBlink.Domain.Interfaces;

namespace BlinkBlink.Infrastructure.Data;

/// <summary>
/// Triển khai IUnitOfWork điều phối giao dịch ADO.NET thông qua DatabaseHelper.
/// </summary>
public class UnitOfWork : IUnitOfWork
{
    private readonly DatabaseHelper _dbHelper;

    public UnitOfWork(DatabaseHelper dbHelper)
    {
        _dbHelper = dbHelper ?? throw new ArgumentNullException(nameof(dbHelper));
    }

    public void BeginTransaction() => _dbHelper.BeginTransaction();

    public void Commit() => _dbHelper.CommitTransaction();

    public void Rollback() => _dbHelper.RollbackTransaction();
}
