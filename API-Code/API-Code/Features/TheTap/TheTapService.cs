using System.Data;
using System.Text.Json;
using API_Code.Features.GoiDichVu;
using Microsoft.Data.SqlClient;

namespace API_Code.Features.TheTap
{
    public class TheTapService
    {
        private readonly string _connectionString;

        private static readonly HashSet<string> AllowedTrangThai = new(StringComparer.OrdinalIgnoreCase)
        {
            "CHO_KICH_HOAT",
            "DANG_HOAT_DONG",
            "HET_HAN",
            "BAO_LUU"
        };

        private const string BaseSelectSql = @"
            SELECT
                tt.ma_the_tap,
                tt.ma_hoi_vien,
                hv.ma_the_code,
                nd.ho_ten AS ten_hoi_vien,
                tt.ma_goi,
                g.ten_goi,
                g.loai_goi,
                g.don_gia,
                tt.ngay_bat_dau,
                tt.ngay_het_han,
                tt.so_buoi_con_lai,
                tt.trang_thai
            FROM the_tap tt
            INNER JOIN hoi_vien hv ON tt.ma_hoi_vien = hv.ma_hoi_vien
            INNER JOIN nguoi_dung nd ON hv.ma_nguoi_dung = nd.ma_nguoi_dung
            INNER JOIN goi_dich_vu g ON tt.ma_goi = g.ma_goi";

        public TheTapService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Không tìm thấy chuỗi kết nối 'DefaultConnection'.");
        }

        public async Task<PagedResult<TheTapDto>> GetAllAsync(TheTapFilterRequest filter)
        {
            var page = filter.Page < 1 ? 1 : filter.Page;
            var pageSize = filter.PageSize < 1 ? 20 : (filter.PageSize > 100 ? 100 : filter.PageSize);
            var offset = (page - 1) * pageSize;

            string? normalizedTrangThai = null;
            if (!string.IsNullOrWhiteSpace(filter.TrangThai))
            {
                normalizedTrangThai = filter.TrangThai.Trim().ToUpperInvariant();
                if (!AllowedTrangThai.Contains(normalizedTrangThai))
                {
                    throw new BusinessException(
                        "Trạng thái không hợp lệ. Chỉ nhận CHO_KICH_HOAT, DANG_HOAT_DONG, HET_HAN hoặc BAO_LUU.", 400);
                }
            }

            var conditions = new List<string>();
            if (filter.MaHoiVien.HasValue)
            {
                conditions.Add("tt.ma_hoi_vien = @maHoiVien");
            }
            if (filter.MaGoi.HasValue)
            {
                conditions.Add("tt.ma_goi = @maGoi");
            }
            if (normalizedTrangThai is not null)
            {
                conditions.Add("tt.trang_thai = @trangThai");
            }
            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                conditions.Add("(hv.ma_the_code LIKE @kw OR nd.ho_ten LIKE @kw OR g.ten_goi LIKE @kw)");
            }

            var whereClause = conditions.Count > 0
                ? "WHERE " + string.Join(" AND ", conditions)
                : string.Empty;

            void BindFilters(SqlCommand cmd)
            {
                if (filter.MaHoiVien.HasValue)
                {
                    cmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = filter.MaHoiVien.Value;
                }
                if (filter.MaGoi.HasValue)
                {
                    cmd.Parameters.Add("@maGoi", SqlDbType.Int).Value = filter.MaGoi.Value;
                }
                if (normalizedTrangThai is not null)
                {
                    cmd.Parameters.Add("@trangThai", SqlDbType.VarChar, 30).Value = normalizedTrangThai;
                }
                if (!string.IsNullOrWhiteSpace(filter.Keyword))
                {
                    cmd.Parameters.Add("@kw", SqlDbType.NVarChar, 120).Value = $"%{filter.Keyword.Trim()}%";
                }
            }

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            var countSql = $@"
                SELECT COUNT(*)
                FROM the_tap tt
                INNER JOIN hoi_vien hv ON tt.ma_hoi_vien = hv.ma_hoi_vien
                INNER JOIN nguoi_dung nd ON hv.ma_nguoi_dung = nd.ma_nguoi_dung
                INNER JOIN goi_dich_vu g ON tt.ma_goi = g.ma_goi
                {whereClause};";

            int totalCount;
            await using (var countCmd = new SqlCommand(countSql, conn))
            {
                BindFilters(countCmd);
                totalCount = Convert.ToInt32(await countCmd.ExecuteScalarAsync());
            }

            var dataSql = $@"
                {BaseSelectSql}
                {whereClause}
                ORDER BY tt.ma_the_tap DESC
                OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";

            var items = new List<TheTapDto>();
            await using (var dataCmd = new SqlCommand(dataSql, conn))
            {
                BindFilters(dataCmd);
                dataCmd.Parameters.Add("@offset", SqlDbType.Int).Value = offset;
                dataCmd.Parameters.Add("@pageSize", SqlDbType.Int).Value = pageSize;

                await using var reader = await dataCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    items.Add(MapToDto(reader));
                }
            }

            return new PagedResult<TheTapDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<TheTapDto> GetByIdAsync(int maTheTap)
        {
            var sql = $"{BaseSelectSql} WHERE tt.ma_the_tap = @maTheTap;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = maTheTap;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy thẻ tập có mã = {maTheTap}.", 404);
            }

            return MapToDto(reader);
        }

        public async Task<TheTapDto> CreateAsync(CreateTheTapRequest req, int maNguoiThucHien)
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                await EnsureUserExistsAsync(conn, tx, maNguoiThucHien);
                await EnsureHoiVienExistsAsync(conn, tx, req.MaHoiVien);

                var goi = await GetGoiDichVuAsync(conn, tx, req.MaGoi);
                if (!goi.DangApDung)
                {
                    throw new BusinessException("Gói dịch vụ này hiện đã ngừng áp dụng.", 400);
                }

                DateOnly? ngayBatDau;
                DateOnly? ngayHetHan;
                string trangThai;

                if (req.KichHoatNgay)
                {
                    ngayBatDau = req.NgayBatDau ?? DateOnly.FromDateTime(DateTime.Today);
                    ngayHetHan = ngayBatDau.Value.AddDays(goi.ThoiHanNgay);
                    trangThai = "DANG_HOAT_DONG";
                }
                else
                {
                    ngayBatDau = req.NgayBatDau;
                    ngayHetHan = req.NgayBatDau.HasValue
                        ? req.NgayBatDau.Value.AddDays(goi.ThoiHanNgay)
                        : null;
                    trangThai = "CHO_KICH_HOAT";
                }

                const string insertSql = @"
                    INSERT INTO the_tap (ma_hoi_vien, ma_goi, ngay_bat_dau, ngay_het_han, so_buoi_con_lai, trang_thai)
                    VALUES (@maHoiVien, @maGoi, @ngayBatDau, @ngayHetHan, @soBuoiConLai, @trangThai);
                    SELECT CAST(SCOPE_IDENTITY() AS INT);";

                int newId;
                await using (var cmd = new SqlCommand(insertSql, conn, tx))
                {
                    cmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = req.MaHoiVien;
                    cmd.Parameters.Add("@maGoi", SqlDbType.Int).Value = goi.MaGoi;
                    cmd.Parameters.Add("@ngayBatDau", SqlDbType.Date).Value = ToDbDate(ngayBatDau);
                    cmd.Parameters.Add("@ngayHetHan", SqlDbType.Date).Value = ToDbDate(ngayHetHan);
                    cmd.Parameters.Add("@soBuoiConLai", SqlDbType.Int).Value = goi.SoBuoiPt;
                    cmd.Parameters.Add("@trangThai", SqlDbType.VarChar, 30).Value = trangThai;

                    newId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                var giaTriMoi = BuildSnapshotJson(newId, goi.MaGoi, ngayBatDau, ngayHetHan, goi.SoBuoiPt, trangThai);
                await InsertAuditLogAsync(
                    conn,
                    tx,
                    newId,
                    goi.MaGoi,
                    maNguoiThucHien,
                    "TAO_MOI",
                    null,
                    giaTriMoi,
                    string.IsNullOrWhiteSpace(req.LyDo) ? "Đăng ký thẻ tập mới" : req.LyDo.Trim());

                await tx.CommitAsync();
                return await GetByIdAsync(newId);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<TheTapDto> KichHoatAsync(int maTheTap, KichHoatTheTapRequest req, int maNguoiThucHien)
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                await EnsureUserExistsAsync(conn, tx, maNguoiThucHien);
                var current = await GetTheTapForUpdateAsync(conn, tx, maTheTap);

                if (!string.Equals(current.TrangThai, "CHO_KICH_HOAT", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BusinessException("Chỉ có thể kích hoạt thẻ đang ở trạng thái CHO_KICH_HOAT.", 409);
                }

                var newNgayBatDau = req.NgayBatDau ?? current.NgayBatDau ?? DateOnly.FromDateTime(DateTime.Today);
                var newNgayHetHan = newNgayBatDau.AddDays(current.ThoiHanNgayGoi);
                const string newTrangThai = "DANG_HOAT_DONG";

                const string updateSql = @"
                    UPDATE the_tap
                    SET ngay_bat_dau = @ngayBatDau,
                        ngay_het_han = @ngayHetHan,
                        trang_thai = @trangThai
                    WHERE ma_the_tap = @maTheTap;";

                await using (var cmd = new SqlCommand(updateSql, conn, tx))
                {
                    cmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = maTheTap;
                    cmd.Parameters.Add("@ngayBatDau", SqlDbType.Date).Value = newNgayBatDau.ToDateTime(TimeOnly.MinValue);
                    cmd.Parameters.Add("@ngayHetHan", SqlDbType.Date).Value = newNgayHetHan.ToDateTime(TimeOnly.MinValue);
                    cmd.Parameters.Add("@trangThai", SqlDbType.VarChar, 30).Value = newTrangThai;
                    await cmd.ExecuteNonQueryAsync();
                }

                var giaTriCu = BuildSnapshotJson(
                    current.MaTheTap, current.MaGoi, current.NgayBatDau, current.NgayHetHan, current.SoBuoiConLai, current.TrangThai);
                var giaTriMoi = BuildSnapshotJson(
                    current.MaTheTap, current.MaGoi, newNgayBatDau, newNgayHetHan, current.SoBuoiConLai, newTrangThai);

                // Ghi loai_thao_tac = 'TAO_MOI' để khớp ràng buộc CHECK sẵn của lich_su_thay_doi_goi
                await InsertAuditLogAsync(
                    conn,
                    tx,
                    maTheTap,
                    current.MaGoi,
                    maNguoiThucHien,
                    "TAO_MOI",
                    giaTriCu,
                    giaTriMoi,
                    string.IsNullOrWhiteSpace(req.LyDo) ? "Kích hoạt thẻ tập" : req.LyDo.Trim());

                await tx.CommitAsync();
                return await GetByIdAsync(maTheTap);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<TheTapDto> GiaHanAsync(int maTheTap, GiaHanTheTapRequest req, int maNguoiThucHien)
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                await EnsureUserExistsAsync(conn, tx, maNguoiThucHien);
                var current = await GetTheTapForUpdateAsync(conn, tx, maTheTap);

                if (string.Equals(current.TrangThai, "CHO_KICH_HOAT", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BusinessException("Thẻ chưa được kích hoạt, vui lòng kích hoạt thẻ trước khi gia hạn.", 409);
                }

                var soNgayThem = req.SoNgayThem ?? current.ThoiHanNgayGoi;
                var soBuoiThem = req.SoBuoiPtThem ?? current.SoBuoiPtGoi;

                if (soNgayThem <= 0 && soBuoiThem <= 0)
                {
                    throw new BusinessException("Số ngày gia hạn hoặc số buổi PT cộng thêm phải lớn hơn 0.", 400);
                }

                var today = DateOnly.FromDateTime(DateTime.Today);
                var baseDate = (current.NgayHetHan.HasValue && current.NgayHetHan.Value >= today)
                    ? current.NgayHetHan.Value
                    : today;

                var newNgayBatDau = current.NgayBatDau ?? today;
                var newNgayHetHan = baseDate.AddDays(soNgayThem);
                var newSoBuoi = current.SoBuoiConLai + soBuoiThem;
                var newTrangThai = string.Equals(current.TrangThai, "HET_HAN", StringComparison.OrdinalIgnoreCase)
                    ? "DANG_HOAT_DONG"
                    : current.TrangThai;

                const string updateSql = @"
                    UPDATE the_tap
                    SET ngay_bat_dau = @ngayBatDau,
                        ngay_het_han = @ngayHetHan,
                        so_buoi_con_lai = @soBuoiConLai,
                        trang_thai = @trangThai
                    WHERE ma_the_tap = @maTheTap;";

                await using (var cmd = new SqlCommand(updateSql, conn, tx))
                {
                    cmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = maTheTap;
                    cmd.Parameters.Add("@ngayBatDau", SqlDbType.Date).Value = newNgayBatDau.ToDateTime(TimeOnly.MinValue);
                    cmd.Parameters.Add("@ngayHetHan", SqlDbType.Date).Value = newNgayHetHan.ToDateTime(TimeOnly.MinValue);
                    cmd.Parameters.Add("@soBuoiConLai", SqlDbType.Int).Value = newSoBuoi;
                    cmd.Parameters.Add("@trangThai", SqlDbType.VarChar, 30).Value = newTrangThai;
                    await cmd.ExecuteNonQueryAsync();
                }

                var giaTriCu = BuildSnapshotJson(
                    current.MaTheTap, current.MaGoi, current.NgayBatDau, current.NgayHetHan, current.SoBuoiConLai, current.TrangThai);
                var giaTriMoi = BuildSnapshotJson(
                    current.MaTheTap, current.MaGoi, newNgayBatDau, newNgayHetHan, newSoBuoi, newTrangThai);

                await InsertAuditLogAsync(
                    conn,
                    tx,
                    maTheTap,
                    current.MaGoi,
                    maNguoiThucHien,
                    "GIA_HAN",
                    giaTriCu,
                    giaTriMoi,
                    req.LyDo.Trim());

                await tx.CommitAsync();
                return await GetByIdAsync(maTheTap);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<TheTapDto> BaoLuuAsync(int maTheTap, BaoLuuTheTapRequest req, int maNguoiThucHien)
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                await EnsureUserExistsAsync(conn, tx, maNguoiThucHien);
                var current = await GetTheTapForUpdateAsync(conn, tx, maTheTap);

                string newTrangThai;
                if (req.TamDung)
                {
                    if (string.Equals(current.TrangThai, "BAO_LUU", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new BusinessException("Thẻ hiện đang ở trạng thái bảo lưu.", 409);
                    }
                    if (!string.Equals(current.TrangThai, "DANG_HOAT_DONG", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new BusinessException("Chỉ có thể bảo lưu thẻ đang ở trạng thái DANG_HOAT_DONG.", 409);
                    }
                    newTrangThai = "BAO_LUU";
                }
                else
                {
                    if (!string.Equals(current.TrangThai, "BAO_LUU", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new BusinessException("Thẻ hiện không ở trạng thái bảo lưu.", 409);
                    }
                    if (current.NgayHetHan.HasValue && current.NgayHetHan.Value < DateOnly.FromDateTime(DateTime.Today))
                    {
                        throw new BusinessException("Thẻ đã quá ngày hết hạn, vui lòng gia hạn trước khi mở bảo lưu.", 409);
                    }
                    newTrangThai = "DANG_HOAT_DONG";
                }

                const string updateSql = @"
                    UPDATE the_tap
                    SET trang_thai = @trangThai
                    WHERE ma_the_tap = @maTheTap;";

                await using (var cmd = new SqlCommand(updateSql, conn, tx))
                {
                    cmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = maTheTap;
                    cmd.Parameters.Add("@trangThai", SqlDbType.VarChar, 30).Value = newTrangThai;
                    await cmd.ExecuteNonQueryAsync();
                }

                var giaTriCu = BuildSnapshotJson(
                    current.MaTheTap, current.MaGoi, current.NgayBatDau, current.NgayHetHan, current.SoBuoiConLai, current.TrangThai);
                var giaTriMoi = BuildSnapshotJson(
                    current.MaTheTap, current.MaGoi, current.NgayBatDau, current.NgayHetHan, current.SoBuoiConLai, newTrangThai);

                await InsertAuditLogAsync(
                    conn,
                    tx,
                    maTheTap,
                    current.MaGoi,
                    maNguoiThucHien,
                    "BAO_LUU",
                    giaTriCu,
                    giaTriMoi,
                    req.LyDo.Trim());

                await tx.CommitAsync();
                return await GetByIdAsync(maTheTap);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<TheTapDto> NangCapAsync(int maTheTap, NangCapTheTapRequest req, int maNguoiThucHien)
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                await EnsureUserExistsAsync(conn, tx, maNguoiThucHien);
                var current = await GetTheTapForUpdateAsync(conn, tx, maTheTap);

                if (current.MaGoi == req.MaGoiMoi)
                {
                    throw new BusinessException("Gói mới trùng với gói hiện tại của thẻ.", 409);
                }
                if (string.Equals(current.TrangThai, "HET_HAN", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BusinessException("Thẻ đã hết hạn/bị hủy, không thể nâng cấp. Vui lòng tạo thẻ mới hoặc gia hạn trước.", 409);
                }

                var goiMoi = await GetGoiDichVuAsync(conn, tx, req.MaGoiMoi);
                if (!goiMoi.DangApDung)
                {
                    throw new BusinessException("Gói dịch vụ mới hiện đã ngừng áp dụng.", 400);
                }

                var today = DateOnly.FromDateTime(DateTime.Today);
                DateOnly? newNgayBatDau;
                DateOnly? newNgayHetHan;

                if (string.Equals(current.TrangThai, "CHO_KICH_HOAT", StringComparison.OrdinalIgnoreCase))
                {
                    newNgayBatDau = current.NgayBatDau;
                    newNgayHetHan = current.NgayBatDau.HasValue
                        ? current.NgayBatDau.Value.AddDays(goiMoi.ThoiHanNgay)
                        : null;
                }
                else if (req.CongDonThoiHan)
                {
                    var baseDate = (current.NgayHetHan.HasValue && current.NgayHetHan.Value >= today)
                        ? current.NgayHetHan.Value
                        : today;
                    newNgayBatDau = current.NgayBatDau ?? today;
                    newNgayHetHan = baseDate.AddDays(goiMoi.ThoiHanNgay);
                }
                else
                {
                    newNgayBatDau = today;
                    newNgayHetHan = today.AddDays(goiMoi.ThoiHanNgay);
                }

                var newSoBuoi = req.CongDonBuoiPt
                    ? current.SoBuoiConLai + goiMoi.SoBuoiPt
                    : goiMoi.SoBuoiPt;

                const string updateSql = @"
                    UPDATE the_tap
                    SET ma_goi = @maGoiMoi,
                        ngay_bat_dau = @ngayBatDau,
                        ngay_het_han = @ngayHetHan,
                        so_buoi_con_lai = @soBuoiConLai
                    WHERE ma_the_tap = @maTheTap;";

                await using (var cmd = new SqlCommand(updateSql, conn, tx))
                {
                    cmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = maTheTap;
                    cmd.Parameters.Add("@maGoiMoi", SqlDbType.Int).Value = goiMoi.MaGoi;
                    cmd.Parameters.Add("@ngayBatDau", SqlDbType.Date).Value = ToDbDate(newNgayBatDau);
                    cmd.Parameters.Add("@ngayHetHan", SqlDbType.Date).Value = ToDbDate(newNgayHetHan);
                    cmd.Parameters.Add("@soBuoiConLai", SqlDbType.Int).Value = newSoBuoi;
                    await cmd.ExecuteNonQueryAsync();
                }

                var giaTriCu = BuildSnapshotJson(
                    current.MaTheTap, current.MaGoi, current.NgayBatDau, current.NgayHetHan, current.SoBuoiConLai, current.TrangThai);
                var giaTriMoi = BuildSnapshotJson(
                    current.MaTheTap, goiMoi.MaGoi, newNgayBatDau, newNgayHetHan, newSoBuoi, current.TrangThai);

                await InsertAuditLogAsync(
                    conn,
                    tx,
                    maTheTap,
                    goiMoi.MaGoi,
                    maNguoiThucHien,
                    "NANG_CAP",
                    giaTriCu,
                    giaTriMoi,
                    req.LyDo.Trim());

                await tx.CommitAsync();
                return await GetByIdAsync(maTheTap);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<TheTapDto> HuyTheAsync(int maTheTap, string? lyDo, int maNguoiThucHien)
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                await EnsureUserExistsAsync(conn, tx, maNguoiThucHien);
                var current = await GetTheTapForUpdateAsync(conn, tx, maTheTap);

                if (string.Equals(current.TrangThai, "HET_HAN", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BusinessException("Thẻ hiện đã ở trạng thái HET_HAN / đã bị hủy.", 409);
                }

                const string newTrangThai = "HET_HAN";
                const string updateSql = @"
                    UPDATE the_tap
                    SET trang_thai = @trangThai
                    WHERE ma_the_tap = @maTheTap;";

                await using (var cmd = new SqlCommand(updateSql, conn, tx))
                {
                    cmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = maTheTap;
                    cmd.Parameters.Add("@trangThai", SqlDbType.VarChar, 30).Value = newTrangThai;
                    await cmd.ExecuteNonQueryAsync();
                }

                var giaTriCu = BuildSnapshotJson(
                    current.MaTheTap, current.MaGoi, current.NgayBatDau, current.NgayHetHan, current.SoBuoiConLai, current.TrangThai);
                var giaTriMoi = BuildSnapshotJson(
                    current.MaTheTap, current.MaGoi, current.NgayBatDau, current.NgayHetHan, current.SoBuoiConLai, newTrangThai);

                await InsertAuditLogAsync(
                    conn,
                    tx,
                    maTheTap,
                    current.MaGoi,
                    maNguoiThucHien,
                    "HUY_THE",
                    giaTriCu,
                    giaTriMoi,
                    string.IsNullOrWhiteSpace(lyDo) ? "Hủy thẻ tập" : lyDo.Trim());

                await tx.CommitAsync();
                return await GetByIdAsync(maTheTap);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        private static async Task EnsureUserExistsAsync(SqlConnection conn, SqlTransaction tx, int maNguoiThucHien)
        {
            const string sql = "SELECT COUNT(1) FROM nguoi_dung WHERE ma_nguoi_dung = @id;";
            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = maNguoiThucHien;
            if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 0)
            {
                throw new BusinessException($"Không tìm thấy người thực hiện có mã = {maNguoiThucHien}.", 404);
            }
        }

        private static async Task EnsureHoiVienExistsAsync(SqlConnection conn, SqlTransaction tx, int maHoiVien)
        {
            const string sql = "SELECT COUNT(1) FROM hoi_vien WHERE ma_hoi_vien = @id;";
            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = maHoiVien;
            if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 0)
            {
                throw new BusinessException($"Không tìm thấy hội viên có mã = {maHoiVien}.", 404);
            }
        }

        private static async Task<GoiInfo> GetGoiDichVuAsync(SqlConnection conn, SqlTransaction tx, int maGoi)
        {
            const string sql = @"
                SELECT ma_goi, thoi_han_ngay, so_buoi_pt, dang_ap_dung
                FROM goi_dich_vu
                WHERE ma_goi = @maGoi;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maGoi", SqlDbType.Int).Value = maGoi;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy gói dịch vụ có mã = {maGoi}.", 404);
            }

            var ordThoiHan = reader.GetOrdinal("thoi_han_ngay");
            var ordSoBuoi = reader.GetOrdinal("so_buoi_pt");

            return new GoiInfo(
                reader.GetInt32(reader.GetOrdinal("ma_goi")),
                reader.IsDBNull(ordThoiHan) ? 0 : reader.GetInt32(ordThoiHan),
                reader.IsDBNull(ordSoBuoi) ? 0 : reader.GetInt32(ordSoBuoi),
                reader.GetBoolean(reader.GetOrdinal("dang_ap_dung")));
        }

        private static async Task<TheTapSnapshot> GetTheTapForUpdateAsync(
            SqlConnection conn,
            SqlTransaction tx,
            int maTheTap)
        {
            const string sql = @"
                SELECT
                    tt.ma_the_tap,
                    tt.ma_goi,
                    tt.ngay_bat_dau,
                    tt.ngay_het_han,
                    tt.so_buoi_con_lai,
                    tt.trang_thai,
                    g.thoi_han_ngay,
                    g.so_buoi_pt
                FROM the_tap tt WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN goi_dich_vu g ON tt.ma_goi = g.ma_goi
                WHERE tt.ma_the_tap = @maTheTap;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = maTheTap;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy thẻ tập có mã = {maTheTap}.", 404);
            }

            var ordBatDau = reader.GetOrdinal("ngay_bat_dau");
            var ordHetHan = reader.GetOrdinal("ngay_het_han");
            var ordSoBuoi = reader.GetOrdinal("so_buoi_con_lai");
            var ordThoiHanGoi = reader.GetOrdinal("thoi_han_ngay");
            var ordSoBuoiGoi = reader.GetOrdinal("so_buoi_pt");

            return new TheTapSnapshot(
                reader.GetInt32(reader.GetOrdinal("ma_the_tap")),
                reader.GetInt32(reader.GetOrdinal("ma_goi")),
                reader.IsDBNull(ordBatDau) ? null : DateOnly.FromDateTime(reader.GetDateTime(ordBatDau)),
                reader.IsDBNull(ordHetHan) ? null : DateOnly.FromDateTime(reader.GetDateTime(ordHetHan)),
                reader.IsDBNull(ordSoBuoi) ? 0 : reader.GetInt32(ordSoBuoi),
                reader.GetString(reader.GetOrdinal("trang_thai")),
                reader.IsDBNull(ordThoiHanGoi) ? 0 : reader.GetInt32(ordThoiHanGoi),
                reader.IsDBNull(ordSoBuoiGoi) ? 0 : reader.GetInt32(ordSoBuoiGoi));
        }

        private static async Task InsertAuditLogAsync(
            SqlConnection conn,
            SqlTransaction tx,
            int maTheTap,
            int maGoi,
            int maNguoiThucHien,
            string loaiThaoTac,
            string? giaTriCu,
            string giaTriMoi,
            string lyDo)
        {
            const string sql = @"
                INSERT INTO lich_su_thay_doi_goi
                    (ma_the_tap, ma_goi, ma_nguoi_thuc_hien, loai_thao_tac, gia_tri_cu, gia_tri_moi, ly_do)
                VALUES
                    (@maTheTap, @maGoi, @maNguoiThucHien, @loaiThaoTac, @giaTriCu, @giaTriMoi, @lyDo);";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = maTheTap;
            cmd.Parameters.Add("@maGoi", SqlDbType.Int).Value = maGoi;
            cmd.Parameters.Add("@maNguoiThucHien", SqlDbType.Int).Value = maNguoiThucHien;
            cmd.Parameters.Add("@loaiThaoTac", SqlDbType.VarChar, 30).Value = loaiThaoTac;
            cmd.Parameters.Add("@giaTriCu", SqlDbType.NVarChar, -1).Value =
                giaTriCu is null ? DBNull.Value : giaTriCu;
            cmd.Parameters.Add("@giaTriMoi", SqlDbType.NVarChar, -1).Value = giaTriMoi;
            cmd.Parameters.Add("@lyDo", SqlDbType.NVarChar, 500).Value = lyDo;

            await cmd.ExecuteNonQueryAsync();
        }

        private static string BuildSnapshotJson(
            int maTheTap,
            int maGoi,
            DateOnly? ngayBatDau,
            DateOnly? ngayHetHan,
            int soBuoiConLai,
            string trangThai)
        {
            return JsonSerializer.Serialize(new
            {
                ma_the_tap = maTheTap,
                ma_goi = maGoi,
                ngay_bat_dau = ngayBatDau?.ToString("yyyy-MM-dd"),
                ngay_het_han = ngayHetHan?.ToString("yyyy-MM-dd"),
                so_buoi_con_lai = soBuoiConLai,
                trang_thai = trangThai
            });
        }

        private static object ToDbDate(DateOnly? value)
            => value.HasValue ? value.Value.ToDateTime(TimeOnly.MinValue) : DBNull.Value;

        private static TheTapDto MapToDto(SqlDataReader reader)
        {
            var ordTenHoiVien = reader.GetOrdinal("ten_hoi_vien");
            var ordNgayBatDau = reader.GetOrdinal("ngay_bat_dau");
            var ordNgayHetHan = reader.GetOrdinal("ngay_het_han");
            var ordSoBuoi = reader.GetOrdinal("so_buoi_con_lai");

            return new TheTapDto
            {
                MaTheTap = reader.GetInt32(reader.GetOrdinal("ma_the_tap")),
                MaHoiVien = reader.GetInt32(reader.GetOrdinal("ma_hoi_vien")),
                MaTheCode = reader.GetString(reader.GetOrdinal("ma_the_code")),
                TenHoiVien = reader.IsDBNull(ordTenHoiVien) ? string.Empty : reader.GetString(ordTenHoiVien),
                MaGoi = reader.GetInt32(reader.GetOrdinal("ma_goi")),
                TenGoi = reader.GetString(reader.GetOrdinal("ten_goi")),
                LoaiGoi = reader.GetString(reader.GetOrdinal("loai_goi")),
                DonGia = reader.GetDecimal(reader.GetOrdinal("don_gia")),
                NgayBatDau = reader.IsDBNull(ordNgayBatDau)
                    ? null
                    : DateOnly.FromDateTime(reader.GetDateTime(ordNgayBatDau)),
                NgayHetHan = reader.IsDBNull(ordNgayHetHan)
                    ? null
                    : DateOnly.FromDateTime(reader.GetDateTime(ordNgayHetHan)),
                SoBuoiConLai = reader.IsDBNull(ordSoBuoi) ? 0 : reader.GetInt32(ordSoBuoi),
                TrangThai = reader.GetString(reader.GetOrdinal("trang_thai"))
            };
        }

        private sealed record GoiInfo(int MaGoi, int ThoiHanNgay, int SoBuoiPt, bool DangApDung);

        private sealed record TheTapSnapshot(
            int MaTheTap,
            int MaGoi,
            DateOnly? NgayBatDau,
            DateOnly? NgayHetHan,
            int SoBuoiConLai,
            string TrangThai,
            int ThoiHanNgayGoi,
            int SoBuoiPtGoi);
    }
}