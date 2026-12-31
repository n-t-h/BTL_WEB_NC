using System.Data;
using API_Code.Features.GoiDichVu;
using Microsoft.Data.SqlClient;

namespace API_Code.Features.BuoiTap
{
    public class BuoiTapService
    {
        private readonly string _connectionString;

        private const string BaseSelectSql = @"
            SELECT
                bt.ma_buoi_tap,
                bt.ma_lich_tap,
                lt.ma_hoi_vien,
                hv.ma_the_code,
                ndhv.ho_ten AS ten_hoi_vien,
                lt.ma_pt,
                ndpt.ho_ten AS ten_pt,
                lt.ma_co_so,
                cs.ten_phong_thiet_bi,
                lt.thoi_gian_bat_dau,
                lt.thoi_gian_ket_thuc,
                lt.trang_thai AS trang_thai_lich_tap,
                bt.thoi_gian_diem_danh,
                bt.noi_dung_bai_tap,
                bt.ghi_chu_cua_pt,
                bt.danh_gia_sao
            FROM buoi_tap bt
            INNER JOIN lich_tap_pt lt ON bt.ma_lich_tap = lt.ma_lich_tap
            INNER JOIN hoi_vien hv ON lt.ma_hoi_vien = hv.ma_hoi_vien
            INNER JOIN nguoi_dung ndhv ON hv.ma_nguoi_dung = ndhv.ma_nguoi_dung
            INNER JOIN huan_luyen_vien pt ON lt.ma_pt = pt.ma_pt
            INNER JOIN nguoi_dung ndpt ON pt.ma_nguoi_dung = ndpt.ma_nguoi_dung
            INNER JOIN phong_tap_thiet_bi cs ON lt.ma_co_so = cs.ma_co_so";

        public BuoiTapService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Không tìm thấy chuỗi kết nối 'DefaultConnection'.");
        }

        public async Task<PagedResult<BuoiTapDto>> GetAllAsync(BuoiTapFilterRequest filter)
        {
            var page = filter.Page < 1 ? 1 : filter.Page;
            var pageSize = filter.PageSize < 1 ? 20 : (filter.PageSize > 100 ? 100 : filter.PageSize);
            var offset = (page - 1) * pageSize;

            if (filter.TuNgay.HasValue && filter.DenNgay.HasValue && filter.TuNgay.Value > filter.DenNgay.Value)
            {
                throw new BusinessException("Từ ngày không được lớn hơn đến ngày.", 400);
            }

            ValidateRating(filter.DanhGiaMin, "Đánh giá tối thiểu");
            ValidateRating(filter.DanhGiaMax, "Đánh giá tối đa");
            if (filter.DanhGiaMin.HasValue && filter.DanhGiaMax.HasValue && filter.DanhGiaMin.Value > filter.DanhGiaMax.Value)
            {
                throw new BusinessException("Đánh giá tối thiểu không được lớn hơn đánh giá tối đa.", 400);
            }

            var conditions = new List<string>();
            if (filter.MaLichTap.HasValue)
            {
                conditions.Add("bt.ma_lich_tap = @maLichTap");
            }
            if (filter.MaHoiVien.HasValue)
            {
                conditions.Add("lt.ma_hoi_vien = @maHoiVien");
            }
            if (filter.MaPt.HasValue)
            {
                conditions.Add("lt.ma_pt = @maPt");
            }
            if (filter.DanhGiaMin.HasValue)
            {
                conditions.Add("bt.danh_gia_sao >= @danhGiaMin");
            }
            if (filter.DanhGiaMax.HasValue)
            {
                conditions.Add("bt.danh_gia_sao <= @danhGiaMax");
            }
            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                conditions.Add(@"(
                    hv.ma_the_code LIKE @kw
                    OR ndhv.ho_ten LIKE @kw
                    OR ndpt.ho_ten LIKE @kw
                    OR bt.noi_dung_bai_tap LIKE @kw
                )");
            }
            if (filter.TuNgay.HasValue)
            {
                conditions.Add("bt.thoi_gian_diem_danh >= @tuNgay");
            }
            if (filter.DenNgay.HasValue && filter.DenNgay.Value < DateOnly.MaxValue)
            {
                conditions.Add("bt.thoi_gian_diem_danh < @denNgayNext");
            }

            var whereClause = conditions.Count > 0
                ? "WHERE " + string.Join(" AND ", conditions)
                : string.Empty;

            void BindFilters(SqlCommand cmd)
            {
                if (filter.MaLichTap.HasValue)
                {
                    cmd.Parameters.Add("@maLichTap", SqlDbType.Int).Value = filter.MaLichTap.Value;
                }
                if (filter.MaHoiVien.HasValue)
                {
                    cmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = filter.MaHoiVien.Value;
                }
                if (filter.MaPt.HasValue)
                {
                    cmd.Parameters.Add("@maPt", SqlDbType.Int).Value = filter.MaPt.Value;
                }
                if (filter.DanhGiaMin.HasValue)
                {
                    cmd.Parameters.Add("@danhGiaMin", SqlDbType.Int).Value = filter.DanhGiaMin.Value;
                }
                if (filter.DanhGiaMax.HasValue)
                {
                    cmd.Parameters.Add("@danhGiaMax", SqlDbType.Int).Value = filter.DanhGiaMax.Value;
                }
                if (!string.IsNullOrWhiteSpace(filter.Keyword))
                {
                    cmd.Parameters.Add("@kw", SqlDbType.NVarChar, 260).Value = $"%{filter.Keyword.Trim()}%";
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
                FROM buoi_tap bt
                INNER JOIN lich_tap_pt lt ON bt.ma_lich_tap = lt.ma_lich_tap
                INNER JOIN hoi_vien hv ON lt.ma_hoi_vien = hv.ma_hoi_vien
                INNER JOIN nguoi_dung ndhv ON hv.ma_nguoi_dung = ndhv.ma_nguoi_dung
                INNER JOIN huan_luyen_vien pt ON lt.ma_pt = pt.ma_pt
                INNER JOIN nguoi_dung ndpt ON pt.ma_nguoi_dung = ndpt.ma_nguoi_dung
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
                ORDER BY bt.thoi_gian_diem_danh DESC, bt.ma_buoi_tap DESC
                OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";

            var items = new List<BuoiTapDto>();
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

            return new PagedResult<BuoiTapDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<BuoiTapDto> GetByIdAsync(int maBuoiTap)
        {
            var sql = $"{BaseSelectSql} WHERE bt.ma_buoi_tap = @maBuoiTap;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maBuoiTap", SqlDbType.Int).Value = maBuoiTap;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy nhật ký buổi tập có mã = {maBuoiTap}.", 404);
            }

            return MapToDto(reader);
        }

        public async Task<BuoiTapDto> GetByLichTapAsync(int maLichTap)
        {
            var sql = $"{BaseSelectSql} WHERE bt.ma_lich_tap = @maLichTap;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maLichTap", SqlDbType.Int).Value = maLichTap;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Chưa có nhật ký buổi tập cho lịch tập có mã = {maLichTap}.", 404);
            }

            return MapToDto(reader);
        }

        public async Task<BuoiTapDto> CreateAsync(CreateBuoiTapRequest req)
        {
            ValidateRating(req.DanhGiaSao, "Đánh giá sao");

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                // 1. Kiểm tra lịch tập tồn tại và ở trạng thái hợp lệ (DA_XAC_NHAN hoặc HOAN_THANH)
                string? trangThaiLich;
                const string checkLichSql = @"
                    SELECT trang_thai
                    FROM lich_tap_pt WITH (UPDLOCK, HOLDLOCK)
                    WHERE ma_lich_tap = @maLichTap;";

                await using (var cmd = new SqlCommand(checkLichSql, conn, tx))
                {
                    cmd.Parameters.Add("@maLichTap", SqlDbType.Int).Value = req.MaLichTap;
                    var result = await cmd.ExecuteScalarAsync();
                    if (result is null || result == DBNull.Value)
                    {
                        throw new BusinessException($"Không tìm thấy lịch tập PT có mã = {req.MaLichTap}.", 404);
                    }
                    trangThaiLich = result.ToString()?.Trim().ToUpperInvariant();
                }

                if (trangThaiLich is not ("DA_XAC_NHAN" or "HOAN_THANH"))
                {
                    throw new BusinessException(
                        $"Chỉ có thể tạo nhật ký buổi tập cho lịch ở trạng thái DA_XAC_NHAN hoặc HOAN_THANH (hiện tại: {trangThaiLich}).",
                        409);
                }

                // 2. Đảm bảo 1-1: mỗi lịch tập chỉ có duy nhất 1 nhật ký buổi tập
                const string checkDupSql = "SELECT COUNT(1) FROM buoi_tap WITH (UPDLOCK, HOLDLOCK) WHERE ma_lich_tap = @maLichTap;";
                await using (var cmd = new SqlCommand(checkDupSql, conn, tx))
                {
                    cmd.Parameters.Add("@maLichTap", SqlDbType.Int).Value = req.MaLichTap;
                    if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0)
                    {
                        throw new BusinessException($"Lịch tập có mã = {req.MaLichTap} đã có nhật ký buổi tập.", 409);
                    }
                }

                var noiDung = NormalizeOptionalText(req.NoiDungBaiTap);
                var ghiChuPt = NormalizeOptionalText(req.GhiChuCuaPt);

                const string insertSql = @"
                    INSERT INTO buoi_tap (ma_lich_tap, thoi_gian_diem_danh, noi_dung_bai_tap, ghi_chu_cua_pt, danh_gia_sao)
                    VALUES (@maLichTap, COALESCE(@thoiGianDiemDanh, GETDATE()), @noiDungBaiTap, @ghiChuCuaPt, @danhGiaSao);
                    SELECT CAST(SCOPE_IDENTITY() AS INT);";

                int newId;
                await using (var cmd = new SqlCommand(insertSql, conn, tx))
                {
                    cmd.Parameters.Add("@maLichTap", SqlDbType.Int).Value = req.MaLichTap;

                    var tdParam = cmd.Parameters.Add("@thoiGianDiemDanh", SqlDbType.DateTime2);
                    tdParam.Value = req.ThoiGianDiemDanh.HasValue ? req.ThoiGianDiemDanh.Value : DBNull.Value;

                    cmd.Parameters.Add("@noiDungBaiTap", SqlDbType.NVarChar, 255).Value =
                        noiDung is null ? DBNull.Value : noiDung;

                    var ghiChuParam = cmd.Parameters.Add("@ghiChuCuaPt", SqlDbType.NVarChar, -1);
                    ghiChuParam.Value = ghiChuPt is null ? DBNull.Value : ghiChuPt;

                    cmd.Parameters.Add("@danhGiaSao", SqlDbType.Int).Value =
                        req.DanhGiaSao.HasValue ? req.DanhGiaSao.Value : DBNull.Value;

                    newId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                await tx.CommitAsync();
                return await GetByIdAsync(newId);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                await tx.RollbackAsync();
                throw new BusinessException($"Lịch tập có mã = {req.MaLichTap} đã có nhật ký buổi tập.", 409);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<BuoiTapDto> UpdateAsync(int maBuoiTap, UpdateBuoiTapRequest req)
        {
            ValidateRating(req.DanhGiaSao, "Đánh giá sao");

            var noiDung = NormalizeOptionalText(req.NoiDungBaiTap);
            var ghiChuPt = NormalizeOptionalText(req.GhiChuCuaPt);

            const string updateSql = @"
                UPDATE buoi_tap
                SET thoi_gian_diem_danh = COALESCE(@thoiGianDiemDanh, thoi_gian_diem_danh),
                    noi_dung_bai_tap = @noiDungBaiTap,
                    ghi_chu_cua_pt = @ghiChuCuaPt,
                    danh_gia_sao = @danhGiaSao
                WHERE ma_buoi_tap = @maBuoiTap;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(updateSql, conn);
            cmd.Parameters.Add("@maBuoiTap", SqlDbType.Int).Value = maBuoiTap;

            var tdParam = cmd.Parameters.Add("@thoiGianDiemDanh", SqlDbType.DateTime2);
            tdParam.Value = req.ThoiGianDiemDanh.HasValue ? req.ThoiGianDiemDanh.Value : DBNull.Value;

            cmd.Parameters.Add("@noiDungBaiTap", SqlDbType.NVarChar, 255).Value =
                noiDung is null ? DBNull.Value : noiDung;

            var ghiChuParam = cmd.Parameters.Add("@ghiChuCuaPt", SqlDbType.NVarChar, -1);
            ghiChuParam.Value = ghiChuPt is null ? DBNull.Value : ghiChuPt;

            cmd.Parameters.Add("@danhGiaSao", SqlDbType.Int).Value =
                req.DanhGiaSao.HasValue ? req.DanhGiaSao.Value : DBNull.Value;

            var affected = await cmd.ExecuteNonQueryAsync();
            if (affected == 0)
            {
                throw new BusinessException($"Không tìm thấy nhật ký buổi tập có mã = {maBuoiTap}.", 404);
            }

            return await GetByIdAsync(maBuoiTap);
        }

        public async Task<BuoiTapDto> DanhGiaAsync(int maBuoiTap, DanhGiaBuoiTapRequest req)
        {
            if (!req.DanhGiaSao.HasValue)
            {
                throw new BusinessException("Vui lòng chọn số sao đánh giá (từ 1 đến 5).", 400);
            }
            ValidateRating(req.DanhGiaSao, "Đánh giá sao");

            const string sql = @"
                UPDATE buoi_tap
                SET danh_gia_sao = @danhGiaSao
                WHERE ma_buoi_tap = @maBuoiTap;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maBuoiTap", SqlDbType.Int).Value = maBuoiTap;
            cmd.Parameters.Add("@danhGiaSao", SqlDbType.Int).Value = req.DanhGiaSao.Value;

            var affected = await cmd.ExecuteNonQueryAsync();
            if (affected == 0)
            {
                throw new BusinessException($"Không tìm thấy nhật ký buổi tập có mã = {maBuoiTap}.", 404);
            }

            return await GetByIdAsync(maBuoiTap);
        }

        public async Task DeleteAsync(int maBuoiTap)
        {
            const string sql = "DELETE FROM buoi_tap WHERE ma_buoi_tap = @maBuoiTap;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maBuoiTap", SqlDbType.Int).Value = maBuoiTap;

            var affected = await cmd.ExecuteNonQueryAsync();
            if (affected == 0)
            {
                throw new BusinessException($"Không tìm thấy nhật ký buổi tập có mã = {maBuoiTap}.", 404);
            }
        }

        private static void ValidateRating(int? rating, string fieldName)
        {
            if (rating.HasValue && (rating.Value < 1 || rating.Value > 5))
            {
                throw new BusinessException($"{fieldName} phải từ 1 đến 5.", 400);
            }
        }

        private static string? NormalizeOptionalText(string? raw)
        {
            return string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
        }

        private static BuoiTapDto MapToDto(SqlDataReader reader)
        {
            var ordTrangThaiLich = reader.GetOrdinal("trang_thai_lich_tap");
            var ordNoiDung = reader.GetOrdinal("noi_dung_bai_tap");
            var ordGhiChu = reader.GetOrdinal("ghi_chu_cua_pt");
            var ordDanhGia = reader.GetOrdinal("danh_gia_sao");

            return new BuoiTapDto
            {
                MaBuoiTap = reader.GetInt32(reader.GetOrdinal("ma_buoi_tap")),
                MaLichTap = reader.GetInt32(reader.GetOrdinal("ma_lich_tap")),
                MaHoiVien = reader.GetInt32(reader.GetOrdinal("ma_hoi_vien")),
                MaTheCode = reader.GetString(reader.GetOrdinal("ma_the_code")),
                TenHoiVien = reader.GetString(reader.GetOrdinal("ten_hoi_vien")),
                MaPt = reader.GetInt32(reader.GetOrdinal("ma_pt")),
                TenPt = reader.GetString(reader.GetOrdinal("ten_pt")),
                MaCoSo = reader.GetInt32(reader.GetOrdinal("ma_co_so")),
                TenPhongThietBi = reader.GetString(reader.GetOrdinal("ten_phong_thiet_bi")),
                ThoiGianBatDau = reader.GetDateTime(reader.GetOrdinal("thoi_gian_bat_dau")),
                ThoiGianKetThuc = reader.GetDateTime(reader.GetOrdinal("thoi_gian_ket_thuc")),
                TrangThaiLichTap = reader.IsDBNull(ordTrangThaiLich) ? string.Empty : reader.GetString(ordTrangThaiLich),
                ThoiGianDiemDanh = reader.GetDateTime(reader.GetOrdinal("thoi_gian_diem_danh")),
                NoiDungBaiTap = reader.IsDBNull(ordNoiDung) ? null : reader.GetString(ordNoiDung),
                GhiChuCuaPt = reader.IsDBNull(ordGhiChu) ? null : reader.GetString(ordGhiChu),
                DanhGiaSao = reader.IsDBNull(ordDanhGia) ? null : reader.GetInt32(ordDanhGia)
            };
        }
    }
}