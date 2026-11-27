namespace BlinkBlink.Domain.Interfaces;

/// <summary>
/// Giao diện Unit of Work điều phối giao dịch cơ sở dữ liệu (Transaction)
/// cho các Use Case có nhiều thao tác ghi liên tiếp qua nhiều Repository.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Bắt đầu một giao dịch cơ sở dữ liệu.
    /// </summary>
    void BeginTransaction();

    /// <summary>
    /// Xác nhận lưu toàn bộ thay đổi trong giao dịch hiện tại.
    /// </summary>
    void Commit();

    /// <summary>
    /// Hoàn tác toàn bộ thay đổi trong giao dịch hiện tại khi có lỗi.
    /// </summary>
    void Rollback();
}
