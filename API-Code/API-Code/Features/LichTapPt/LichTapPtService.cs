using System.Data;
using API_Code.Features.GoiDichVu;
using Microsoft.Data.SqlClient;

namespace API_Code.Features.LichTapPt
{
    public class LichTapPtService
    {
        private readonly string _connectionString;

        private static readonly HashSet<string> AllowedTrangThai = new(StringComparer.OrdinalIgnoreCase)
        {
            "CHO_DUYET",
            "DA_XAC_NHAN",
            "HOAN_THANH",
            "DA_HUY"
        };

        private const string BaseSelectSql = @"
            SELECT
                lt.ma_lich_tap,
                lt.ma_hoi_vien,
                hv.ma_the_code,
                ndhv.ho_ten AS ten_hoi_vien,
                lt.ma_pt,
                ndpt.ho_ten AS ten_pt,
                lt.ma_co_so,
                cs.ten_phong_thiet_bi,
                cs.phan_loai AS phan_loai_co_so,
                lt.thoi_gian_bat_dau,
                lt.thoi_gian_ket_thuc,
                lt.trang_thai,
                lt.ly_do_huy,
                lt.ngay_tao
            FROM lich_tap_pt lt
            INNER JOIN hoi_vien hv ON lt.ma_hoi_vien = hv.ma_hoi_vien
            INNER JOIN nguoi_dung ndhv ON hv.ma_nguoi_dung = ndhv.ma_nguoi_dung
            INNER JOIN huan_luyen_vien pt ON lt.ma_pt = pt.ma_pt
            INNER JOIN nguoi_dung ndpt ON pt.ma_nguoi_dung = ndpt.ma_nguoi_dung
            INNER JOIN phong_tap_thiet_bi cs ON lt.ma_co_so = cs.ma_co_so";

        public LichTapPtService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Không tìm thấy chuỗi kết nối 'DefaultConnection'.");
        }

        public async Task<PagedResult<LichTapPtDto>> GetAllAsync(LichTapPtFilterRequest filter)
        {
            var page = filter.Page < 1 ? 1 : filter.Page;
            var pageSize = filter.PageSize < 1 ? 20 : (filter.PageSize > 100 ? 100 : filter.PageSize);
            var offset = (page - 1) * pageSize;

            if (filter.TuNgay.HasValue && filter.DenNgay.HasValue && filter.TuNgay.Value > filter.DenNgay.Value)
            {
                throw new BusinessException("Từ ngày không được lớn hơn đến ngày.", 400);
            }

            string? normalizedTrangThai = null;
            if (!string.IsNullOrWhiteSpace(filter.TrangThai))
            {
                normalizedTrangThai = filter.TrangThai.Trim().ToUpperInvariant();
                if (!AllowedTrangThai.Contains(normalizedTrangThai))
                {
                    throw new BusinessException(
                        "Trạng thái không hợp lệ. Chỉ nhận CHO_DUYET, DA_XAC_NHAN, HOAN_THANH hoặc DA_HUY.", 400);
                }
            }

            var conditions = new List<string>();
            if (filter.MaHoiVien.HasValue)
            {
                conditions.Add("lt.ma_hoi_vien = @maHoiVien");
            }
            if (filter.MaPt.HasValue)
            {
                conditions.Add("lt.ma_pt = @maPt");
            }
            if (filter.MaCoSo.HasValue)
            {
                conditions.Add("lt.ma_co_so = @maCoSo");
            }
            if (normalizedTrangThai is not null)
            {
                conditions.Add("lt.trang_thai = @trangThai");
            }
            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                conditions.Add(@"(
                    hv.ma_the_code LIKE @kw
                    OR ndhv.ho_ten LIKE @kw
                    OR ndpt.ho_ten LIKE @kw
                    OR cs.ten_phong_thiet_bi LIKE @kw
                )");
            }
            if (filter.TuNgay.HasValue)
            {
                conditions.Add("lt.thoi_gian_bat_dau >= @tuNgay");
            }
            if (filter.DenNgay.HasValue && filter.DenNgay.Value < DateOnly.MaxValue)
            {
                conditions.Add("lt.thoi_gian_bat_dau < @denNgayNext");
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
                if (filter.MaPt.HasValue)
                {
                    cmd.Parameters.Add("@maPt", SqlDbType.Int).Value = filter.MaPt.Value;
                }
                if (filter.MaCoSo.HasValue)
                {
                    cmd.Parameters.Add("@maCoSo", SqlDbType.Int).Value = filter.MaCoSo.Value;
                }
                if (normalizedTrangThai is not null)
                {
                    cmd.Parameters.Add("@trangThai", SqlDbType.VarChar, 20).Value = normalizedTrangThai;
                }
                if (!string.IsNullOrWhiteSpace(filter.Keyword))
                {
                    cmd.Parameters.Add("@kw", SqlDbType.NVarChar, 120).Value = $"%{filter.Keyword.Trim()}%";
                }
                if (filter.TuNgay.HasValue)
                {
                    cmd.Parameters.Add("@tuNgay", SqlDbType.DateTime2).Value =
                        filter.TuNgay.Value.ToDateTime(TimeOnly.MinValue);
                }
                if (filter.DenNgay.HasValue && filter.DenNgay.Value < DateOnly.MaxValue)
                {
                    cmd.Parameters.Add("@denNgayNext", SqlDbType.DateTime2).Value =
                        filter.DenNgay.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
                }
            }

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            var countSql = $@"
                SELECT COUNT(*)
                FROM lich_tap_pt lt
                INNER JOIN hoi_vien hv ON lt.ma_hoi_vien = hv.ma_hoi_vien
                INNER JOIN nguoi_dung ndhv ON hv.ma_nguoi_dung = ndhv.ma_nguoi_dung
                INNER JOIN huan_luyen_vien pt ON lt.ma_pt = pt.ma_pt
                INNER JOIN nguoi_dung ndpt ON pt.ma_nguoi_dung = ndpt.ma_nguoi_dung
                INNER JOIN phong_tap_thiet_bi cs ON lt.ma_co_so = cs.ma_co_so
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
                ORDER BY lt.thoi_gian_bat_dau DESC, lt.ma_lich_tap DESC
                OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";

            var items = new List<LichTapPtDto>();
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

            return new PagedResult<LichTapPtDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<LichTapPtDto> GetByIdAsync(int maLichTap)
        {
            var sql = $"{BaseSelectSql} WHERE lt.ma_lich_tap = @maLichTap;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maLichTap", SqlDbType.Int).Value = maLichTap;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy lịch tập PT có mã = {maLichTap}.", 404);
            }

            return MapToDto(reader);
        }

        public async Task<LichTapPtDto> CreateAsync(CreateLichTapPtRequest req)
        {
            var (batDau, ketThuc) = ValidateTimeRange(req.ThoiGianBatDau, req.ThoiGianKetThuc);

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                await EnsureMemberActiveAsync(conn, tx, req.MaHoiVien);
                await EnsurePtAvailableAsync(conn, tx, req.MaPt);
                var sucChuaToiDa = await EnsureFacilityActiveAsync(conn, tx, req.MaCoSo);

                await EnsureActivePtCardExistsAsync(conn, tx, req.MaHoiVien, DateOnly.FromDateTime(batDau));

                await EnsureNoScheduleConflictAsync(
                    conn, tx, req.MaHoiVien, req.MaPt, req.MaCoSo, sucChuaToiDa, batDau, ketThuc, null);

                const string insertSql = @"
                    INSERT INTO lich_tap_pt (ma_hoi_vien, ma_pt, ma_co_so, thoi_gian_bat_dau, thoi_gian_ket_thuc, trang_thai)
                    VALUES (@maHoiVien, @maPt, @maCoSo, @batDau, @ketThuc, 'CHO_DUYET');
                    SELECT CAST(SCOPE_IDENTITY() AS INT);";

                int newId;
                await using (var cmd = new SqlCommand(insertSql, conn, tx))
                {
                    cmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = req.MaHoiVien;
                    cmd.Parameters.Add("@maPt", SqlDbType.Int).Value = req.MaPt;
                    cmd.Parameters.Add("@maCoSo", SqlDbType.Int).Value = req.MaCoSo;
                    cmd.Parameters.Add("@batDau", SqlDbType.DateTime2).Value = batDau;
                    cmd.Parameters.Add("@ketThuc", SqlDbType.DateTime2).Value = ketThuc;

                    newId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                await tx.CommitAsync();
                return await GetByIdAsync(newId);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<LichTapPtDto> UpdateAsync(int maLichTap, UpdateLichTapPtRequest req)
        {
            var (batDau, ketThuc) = ValidateTimeRange(req.ThoiGianBatDau, req.ThoiGianKetThuc);

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                var current = await GetLichTapForUpdateAsync(conn, tx, maLichTap);
                if (current.TrangThai is "HOAN_THANH" or "DA_HUY")
                {
                    throw new BusinessException(
                        $"Không thể chỉnh sửa lịch tập đang ở trạng thái {current.TrangThai}.", 409);
                }

                await EnsureMemberActiveAsync(conn, tx, current.MaHoiVien);
                await EnsurePtAvailableAsync(conn, tx, req.MaPt);
                var sucChuaToiDa = await EnsureFacilityActiveAsync(conn, tx, req.MaCoSo);

                await EnsureActivePtCardExistsAsync(conn, tx, current.MaHoiVien, DateOnly.FromDateTime(batDau));

                await EnsureNoScheduleConflictAsync(
                    conn, tx, current.MaHoiVien, req.MaPt, req.MaCoSo, sucChuaToiDa, batDau, ketThuc, maLichTap);

                const string updateSql = @"
                    UPDATE lich_tap_pt
                    SET ma_pt = @maPt,
                        ma_co_so = @maCoSo,
                        thoi_gian_bat_dau = @batDau,
                        thoi_gian_ket_thuc = @ketThuc
                    WHERE ma_lich_tap = @maLichTap;";

                await using (var cmd = new SqlCommand(updateSql, conn, tx))
                {
                    cmd.Parameters.Add("@maLichTap", SqlDbType.Int).Value = maLichTap;
                    cmd.Parameters.Add("@maPt", SqlDbType.Int).Value = req.MaPt;
                    cmd.Parameters.Add("@maCoSo", SqlDbType.Int).Value = req.MaCoSo;
                    cmd.Parameters.Add("@batDau", SqlDbType.DateTime2).Value = batDau;
                    cmd.Parameters.Add("@ketThuc", SqlDbType.DateTime2).Value = ketThuc;

                    await cmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return await GetByIdAsync(maLichTap);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<LichTapPtDto> XacNhanAsync(int maLichTap)
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                var current = await GetLichTapForUpdateAsync(conn, tx, maLichTap);
                if (current.TrangThai != "CHO_DUYET")
                {
                    throw new BusinessException("Chỉ có thể xác nhận lịch tập đang ở trạng thái CHO_DUYET.", 409);
                }

                await EnsureMemberActiveAsync(conn, tx, current.MaHoiVien);
                await EnsurePtAvailableAsync(conn, tx, current.MaPt);
                var sucChuaToiDa = await EnsureFacilityActiveAsync(conn, tx, current.MaCoSo);

                await EnsureNoScheduleConflictAsync(
                    conn,
                    tx,
                    current.MaHoiVien,
                    current.MaPt,
                    current.MaCoSo,
                    sucChuaToiDa,
                    current.ThoiGianBatDau,
                    current.ThoiGianKetThuc,
                    maLichTap);

                const string updateSql = @"
                    UPDATE lich_tap_pt
                    SET trang_thai = 'DA_XAC_NHAN'
                    WHERE ma_lich_tap = @maLichTap;";

                await using (var cmd = new SqlCommand(updateSql, conn, tx))
                {
                    cmd.Parameters.Add("@maLichTap", SqlDbType.Int).Value = maLichTap;
                    await cmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return await GetByIdAsync(maLichTap);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<LichTapPtDto> HoanThanhAsync(int maLichTap, HoanThanhLichTapPtRequest req)
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                var current = await GetLichTapForUpdateAsync(conn, tx, maLichTap);
                if (current.TrangThai != "DA_XAC_NHAN")
                {
                    throw new BusinessException("Chỉ có thể hoàn thành lịch tập đang ở trạng thái DA_XAC_NHAN.", 409);
                }

                var ngayTap = DateOnly.FromDateTime(current.ThoiGianBatDau);
                var maTheTap = await ResolveCardForDeductionAsync(conn, tx, current.MaHoiVien, req.MaTheTap, ngayTap);

                const string deductSql = @"
                    UPDATE the_tap
                    SET so_buoi_con_lai = so_buoi_con_lai - 1
                    WHERE ma_the_tap = @maTheTap
                      AND so_buoi_con_lai > 0;";

                await using (var deductCmd = new SqlCommand(deductSql, conn, tx))
                {
                    deductCmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = maTheTap;
                    var affected = await deductCmd.ExecuteNonQueryAsync();
                    if (affected == 0)
                    {
                        throw new BusinessException("Thẻ tập không còn buổi PT khả dụng để trừ.", 409);
                    }
                }

                const string updateSql = @"
                    UPDATE lich_tap_pt
                    SET trang_thai = 'HOAN_THANH'
                    WHERE ma_lich_tap = @maLichTap;";

                await using (var updateCmd = new SqlCommand(updateSql, conn, tx))
                {
                    updateCmd.Parameters.Add("@maLichTap", SqlDbType.Int).Value = maLichTap;
                    await updateCmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return await GetByIdAsync(maLichTap);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<LichTapPtDto> HuyLichAsync(int maLichTap, HuyLichTapPtRequest req)
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                var current = await GetLichTapForUpdateAsync(conn, tx, maLichTap);
                if (current.TrangThai == "HOAN_THANH")
                {
                    throw new BusinessException("Không thể hủy lịch tập đã hoàn thành.", 409);
                }
                if (current.TrangThai == "DA_HUY")
                {
                    throw new BusinessException("Lịch tập này đã được hủy trước đó.", 409);
                }

                var lyDo = string.IsNullOrWhiteSpace(req.LyDoHuy) ? null : req.LyDoHuy.Trim();

                const string updateSql = @"
                    UPDATE lich_tap_pt
                    SET trang_thai = 'DA_HUY',
                        ly_do_huy = @lyDoHuy
                    WHERE ma_lich_tap = @maLichTap;";

                await using (var cmd = new SqlCommand(updateSql, conn, tx))
                {
                    cmd.Parameters.Add("@maLichTap", SqlDbType.Int).Value = maLichTap;
                    cmd.Parameters.Add("@lyDoHuy", SqlDbType.NVarChar, 255).Value =
                        lyDo is null ? DBNull.Value : lyDo;
                    await cmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return await GetByIdAsync(maLichTap);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        private static (DateTime BatDau, DateTime KetThuc) ValidateTimeRange(
            DateTime? thoiGianBatDau,
            DateTime? thoiGianKetThuc)
        {
            if (!thoiGianBatDau.HasValue || !thoiGianKetThuc.HasValue)
            {
                throw new BusinessException("Vui lòng nhập đầy đủ thời gian bắt đầu và kết thúc.", 400);
            }

            if (thoiGianKetThuc.Value <= thoiGianBatDau.Value)
            {
                throw new BusinessException("Thời gian kết thúc phải lớn hơn thời gian bắt đầu.", 400);
            }

            return (thoiGianBatDau.Value, thoiGianKetThuc.Value);
        }

        private static async Task<LichTapSnapshot> GetLichTapForUpdateAsync(
            SqlConnection conn,
            SqlTransaction tx,
            int maLichTap)
        {
            const string sql = @"
                SELECT ma_lich_tap, ma_hoi_vien, ma_pt, ma_co_so, thoi_gian_bat_dau, thoi_gian_ket_thuc, trang_thai
                FROM lich_tap_pt WITH (UPDLOCK, HOLDLOCK)
                WHERE ma_lich_tap = @maLichTap;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maLichTap", SqlDbType.Int).Value = maLichTap;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy lịch tập PT có mã = {maLichTap}.", 404);
            }

            var ordTrangThai = reader.GetOrdinal("trang_thai");
            var trangThai = reader.IsDBNull(ordTrangThai)
                ? "CHO_DUYET"
                : reader.GetString(ordTrangThai).Trim().ToUpperInvariant();

            return new LichTapSnapshot(
                reader.GetInt32(reader.GetOrdinal("ma_lich_tap")),
                reader.GetInt32(reader.GetOrdinal("ma_hoi_vien")),
                reader.GetInt32(reader.GetOrdinal("ma_pt")),
                reader.GetInt32(reader.GetOrdinal("ma_co_so")),
                reader.GetDateTime(reader.GetOrdinal("thoi_gian_bat_dau")),
                reader.GetDateTime(reader.GetOrdinal("thoi_gian_ket_thuc")),
                trangThai);
        }

        private static async Task EnsureMemberActiveAsync(SqlConnection conn, SqlTransaction tx, int maHoiVien)
        {
            const string sql = @"
                SELECT nd.trang_thai_hoat_dong
                FROM hoi_vien hv WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN nguoi_dung nd ON hv.ma_nguoi_dung = nd.ma_nguoi_dung
                WHERE hv.ma_hoi_vien = @maHoiVien;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = maHoiVien;

            var result = await cmd.ExecuteScalarAsync();
            if (result is null || result == DBNull.Value)
            {
                throw new BusinessException($"Không tìm thấy hội viên có mã = {maHoiVien}.", 404);
            }

            if (!Convert.ToBoolean(result))
            {
                throw new BusinessException("Tài khoản hội viên hiện đang bị khóa, không thể đặt lịch PT.", 409);
            }
        }

        private static async Task EnsurePtAvailableAsync(SqlConnection conn, SqlTransaction tx, int maPt)
        {
            const string sql = @"
                SELECT pt.trang_thai, nd.trang_thai_hoat_dong
                FROM huan_luyen_vien pt WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN nguoi_dung nd ON pt.ma_nguoi_dung = nd.ma_nguoi_dung
                WHERE pt.ma_pt = @maPt;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maPt", SqlDbType.Int).Value = maPt;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy huấn luyện viên (PT) có mã = {maPt}.", 404);
            }

            var ordTrangThai = reader.GetOrdinal("trang_thai");
            var trangThai = reader.IsDBNull(ordTrangThai)
                ? "SAN_SANG"
                : reader.GetString(ordTrangThai).Trim().ToUpperInvariant();
            var isAccountActive = reader.GetBoolean(reader.GetOrdinal("trang_thai_hoat_dong"));

            if (!isAccountActive || trangThai == "NGHI_VIEC")
            {
                throw new BusinessException("Huấn luyện viên này hiện đã nghỉ việc hoặc bị khóa tài khoản.", 409);
            }
        }

        private static async Task<int> EnsureFacilityActiveAsync(SqlConnection conn, SqlTransaction tx, int maCoSo)
        {
            const string sql = @"
                SELECT suc_chua_toi_da, trang_thai
                FROM phong_tap_thiet_bi WITH (UPDLOCK, HOLDLOCK)
                WHERE ma_co_so = @maCoSo;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maCoSo", SqlDbType.Int).Value = maCoSo;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy phòng tập/thiết bị có mã = {maCoSo}.", 404);
            }

            var sucChuaToiDa = reader.GetInt32(reader.GetOrdinal("suc_chua_toi_da"));
            var ordTrangThai = reader.GetOrdinal("trang_thai");
            var trangThai = reader.IsDBNull(ordTrangThai)
                ? "HOAT_DONG"
                : reader.GetString(ordTrangThai).Trim().ToUpperInvariant();

            if (trangThai != "HOAT_DONG")
            {
                throw new BusinessException(
                    $"Phòng tập/thiết bị hiện đang ở trạng thái {trangThai}, không thể đặt lịch.", 409);
            }

            return sucChuaToiDa;
        }

        private static async Task EnsureActivePtCardExistsAsync(
            SqlConnection conn,
            SqlTransaction tx,
            int maHoiVien,
            DateOnly ngayTap)
        {
            const string sql = @"
                SELECT COUNT(1)
                FROM the_tap WITH (UPDLOCK, HOLDLOCK)
                WHERE ma_hoi_vien = @maHoiVien
                  AND trang_thai = 'DANG_HOAT_DONG'
                  AND ngay_bat_dau <= @ngayTap
                  AND ngay_het_han >= @ngayTap
                  AND so_buoi_con_lai > 0;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = maHoiVien;
            cmd.Parameters.Add("@ngayTap", SqlDbType.Date).Value = ngayTap.ToDateTime(TimeOnly.MinValue);

            if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 0)
            {
                throw new BusinessException(
                    $"Hội viên không có thẻ tập đang hoạt động còn buổi PT khả dụng vào ngày {ngayTap:dd/MM/yyyy}.", 409);
            }
        }

        private static async Task<int> ResolveCardForDeductionAsync(
            SqlConnection conn,
            SqlTransaction tx,
            int maHoiVien,
            int? requestedMaTheTap,
            DateOnly ngayTap)
        {
            if (requestedMaTheTap.HasValue)
            {
                const string sql = @"
                    SELECT ma_hoi_vien, ngay_bat_dau, ngay_het_han, so_buoi_con_lai, trang_thai
                    FROM the_tap WITH (UPDLOCK, HOLDLOCK)
                    WHERE ma_the_tap = @maTheTap;";

                await using var cmd = new SqlCommand(sql, conn, tx);
                cmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = requestedMaTheTap.Value;

                await using var reader = await cmd.ExecuteReaderAsync();
                if (!await reader.ReadAsync())
                {
                    throw new BusinessException($"Không tìm thấy thẻ tập có mã = {requestedMaTheTap.Value}.", 404);
                }

                var cardOwner = reader.GetInt32(reader.GetOrdinal("ma_hoi_vien"));
                var ngayBatDau = DateOnly.FromDateTime(reader.GetDateTime(reader.GetOrdinal("ngay_bat_dau")));
                var ngayHetHan = DateOnly.FromDateTime(reader.GetDateTime(reader.GetOrdinal("ngay_het_han")));
                var soBuoiConLai = reader.GetInt32(reader.GetOrdinal("so_buoi_con_lai"));
                var ordTrangThai = reader.GetOrdinal("trang_thai");
                var trangThai = reader.IsDBNull(ordTrangThai)
                    ? string.Empty
                    : reader.GetString(ordTrangThai).Trim().ToUpperInvariant();

                if (cardOwner != maHoiVien)
                {
                    throw new BusinessException("Thẻ tập được chọn không thuộc về hội viên của lịch tập này.", 400);
                }
                if (trangThai != "DANG_HOAT_DONG")
                {
                    throw new BusinessException($"Thẻ tập đang ở trạng thái {trangThai}, không thể trừ buổi PT.", 409);
                }
                if (ngayTap < ngayBatDau || ngayTap > ngayHetHan)
                {
                    throw new BusinessException(
                        $"Ngày tập ({ngayTap:dd/MM/yyyy}) nằm ngoài thời hạn hiệu lực của thẻ tập.", 409);
                }
                if (soBuoiConLai <= 0)
                {
                    throw new BusinessException("Thẻ tập này đã hết số buổi PT còn lại.", 409);
                }

                return requestedMaTheTap.Value;
            }

            const string autoSql = @"
                SELECT TOP 1 ma_the_tap
                FROM the_tap WITH (UPDLOCK, HOLDLOCK)
                WHERE ma_hoi_vien = @maHoiVien
                  AND trang_thai = 'DANG_HOAT_DONG'
                  AND ngay_bat_dau <= @ngayTap
                  AND ngay_het_han >= @ngayTap
                  AND so_buoi_con_lai > 0
                ORDER BY ngay_het_han ASC, ma_the_tap ASC;";

            await using var autoCmd = new SqlCommand(autoSql, conn, tx);
            autoCmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = maHoiVien;
            autoCmd.Parameters.Add("@ngayTap", SqlDbType.Date).Value = ngayTap.ToDateTime(TimeOnly.MinValue);

            var result = await autoCmd.ExecuteScalarAsync();
            if (result is null || result == DBNull.Value)
            {
                throw new BusinessException(
                    $"Hội viên không còn thẻ tập đang hoạt động có buổi PT khả dụng cho ngày {ngayTap:dd/MM/yyyy}.", 409);
            }

            return Convert.ToInt32(result);
        }

        private static async Task EnsureNoScheduleConflictAsync(
            SqlConnection conn,
            SqlTransaction tx,
            int maHoiVien,
            int maPt,
            int maCoSo,
            int sucChuaToiDa,
            DateTime batDau,
            DateTime ketThuc,
            int? excludeMaLichTap)
        {
            var excludeFilter = excludeMaLichTap.HasValue
                ? "AND ma_lich_tap <> @excludeId"
                : string.Empty;

            // 1. Trùng giờ huấn luyện viên
            var ptSql = $@"
                SELECT COUNT(1)
                FROM lich_tap_pt WITH (UPDLOCK, HOLDLOCK)
                WHERE ma_pt = @maPt
                  AND trang_thai IN ('CHO_DUYET', 'DA_XAC_NHAN')
                  AND thoi_gian_bat_dau < @ketThuc
                  AND thoi_gian_ket_thuc > @batDau
                  {excludeFilter};";

            await using (var cmd = new SqlCommand(ptSql, conn, tx))
            {
                cmd.Parameters.Add("@maPt", SqlDbType.Int).Value = maPt;
                cmd.Parameters.Add("@batDau", SqlDbType.DateTime2).Value = batDau;
                cmd.Parameters.Add("@ketThuc", SqlDbType.DateTime2).Value = ketThuc;
                if (excludeMaLichTap.HasValue)
                {
                    cmd.Parameters.Add("@excludeId", SqlDbType.Int).Value = excludeMaLichTap.Value;
                }

                if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0)
                {
                    throw new BusinessException("Huấn luyện viên đã có lịch tập trùng trong khung giờ này.", 409);
                }
            }

            // 2. Trùng giờ hội viên
            var hvSql = $@"
                SELECT COUNT(1)
                FROM lich_tap_pt WITH (UPDLOCK, HOLDLOCK)
                WHERE ma_hoi_vien = @maHoiVien
                  AND trang_thai IN ('CHO_DUYET', 'DA_XAC_NHAN')
                  AND thoi_gian_bat_dau < @ketThuc
                  AND thoi_gian_ket_thuc > @batDau
                  {excludeFilter};";

            await using (var cmd = new SqlCommand(hvSql, conn, tx))
            {
                cmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = maHoiVien;
                cmd.Parameters.Add("@batDau", SqlDbType.DateTime2).Value = batDau;
                cmd.Parameters.Add("@ketThuc", SqlDbType.DateTime2).Value = ketThuc;
                if (excludeMaLichTap.HasValue)
                {
                    cmd.Parameters.Add("@excludeId", SqlDbType.Int).Value = excludeMaLichTap.Value;
                }

                if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0)
                {
                    throw new BusinessException("Hội viên đã có lịch tập PT khác trùng trong khung giờ này.", 409);
                }
            }

            // 3. Quá sức chứa phòng tập / thiết bị
            var csSql = $@"
                SELECT COUNT(1)
                FROM lich_tap_pt WITH (UPDLOCK, HOLDLOCK)
                WHERE ma_co_so = @maCoSo
                  AND trang_thai IN ('CHO_DUYET', 'DA_XAC_NHAN')
                  AND thoi_gian_bat_dau < @ketThuc
                  AND thoi_gian_ket_thuc > @batDau
                  {excludeFilter};";

            await using (var cmd = new SqlCommand(csSql, conn, tx))
            {
                cmd.Parameters.Add("@maCoSo", SqlDbType.Int).Value = maCoSo;
                cmd.Parameters.Add("@batDau", SqlDbType.DateTime2).Value = batDau;
                cmd.Parameters.Add("@ketThuc", SqlDbType.DateTime2).Value = ketThuc;
                if (excludeMaLichTap.HasValue)
                {
                    cmd.Parameters.Add("@excludeId", SqlDbType.Int).Value = excludeMaLichTap.Value;
                }

                var currentBookings = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                if (currentBookings >= sucChuaToiDa)
                {
                    throw new BusinessException(
                        $"Phòng tập/thiết bị đã kín sức chứa ({sucChuaToiDa}) trong khung giờ này.", 409);
                }
            }
        }

        private static LichTapPtDto MapToDto(SqlDataReader reader)
        {
            var ordTrangThai = reader.GetOrdinal("trang_thai");
            var ordLyDoHuy = reader.GetOrdinal("ly_do_huy");
            var ordNgayTao = reader.GetOrdinal("ngay_tao");

            return new LichTapPtDto
            {
                MaLichTap = reader.GetInt32(reader.GetOrdinal("ma_lich_tap")),
                MaHoiVien = reader.GetInt32(reader.GetOrdinal("ma_hoi_vien")),
                MaTheCode = reader.GetString(reader.GetOrdinal("ma_the_code")),
                TenHoiVien = reader.GetString(reader.GetOrdinal("ten_hoi_vien")),
                MaPt = reader.GetInt32(reader.GetOrdinal("ma_pt")),
                TenPt = reader.GetString(reader.GetOrdinal("ten_pt")),
                MaCoSo = reader.GetInt32(reader.GetOrdinal("ma_co_so")),
                TenPhongThietBi = reader.GetString(reader.GetOrdinal("ten_phong_thiet_bi")),
                PhanLoaiCoSo = reader.GetString(reader.GetOrdinal("phan_loai_co_so")),
                ThoiGianBatDau = reader.GetDateTime(reader.GetOrdinal("thoi_gian_bat_dau")),
                ThoiGianKetThuc = reader.GetDateTime(reader.GetOrdinal("thoi_gian_ket_thuc")),
                TrangThai = reader.IsDBNull(ordTrangThai) ? "CHO_DUYET" : reader.GetString(ordTrangThai),
                LyDoHuy = reader.IsDBNull(ordLyDoHuy) ? null : reader.GetString(ordLyDoHuy),
                NgayTao = reader.IsDBNull(ordNgayTao) ? DateTime.MinValue : reader.GetDateTime(ordNgayTao)
            };
        }

        private sealed record LichTapSnapshot(
            int MaLichTap,
            int MaHoiVien,
            int MaPt,
            int MaCoSo,
            DateTime ThoiGianBatDau,
            DateTime ThoiGianKetThuc,
            string TrangThai);
    }
}