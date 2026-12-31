using System.Data;
using API_Code.Features.GoiDichVu;
using Microsoft.Data.SqlClient;

namespace API_Code.Features.HuanLuyenVien
{
    public class HuanLuyenVienService
    {
        private readonly string _connectionString;

        private static readonly HashSet<string> AllowedTrangThai = new(StringComparer.OrdinalIgnoreCase)
        {
            "SAN_SANG",
            "DANG_BAN",
            "NGHI_VIEC"
        };

        private const string BaseSelectSql = @"
            SELECT
                pt.ma_pt,
                pt.ma_nguoi_dung,
                nd.ten_dang_nhap,
                nd.ho_ten,
                nd.so_dien_thoai,
                nd.email,
                nd.trang_thai_hoat_dong,
                pt.chuyen_mon,
                pt.so_nam_kinh_nghiem,
                pt.gia_thue_theo_gio,
                pt.trang_thai,
                nd.ngay_tao
            FROM huan_luyen_vien pt
            INNER JOIN nguoi_dung nd ON pt.ma_nguoi_dung = nd.ma_nguoi_dung";

        public HuanLuyenVienService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Không tìm thấy chuỗi kết nối 'DefaultConnection'.");
        }

        public async Task<PagedResult<HuanLuyenVienDto>> GetAllAsync(HuanLuyenVienFilterRequest filter)
        {
            var page = filter.Page < 1 ? 1 : filter.Page;
            var pageSize = filter.PageSize < 1 ? 20 : (filter.PageSize > 100 ? 100 : filter.PageSize);
            var offset = (page - 1) * pageSize;

            if (filter.GiaMin.HasValue && filter.GiaMax.HasValue && filter.GiaMin.Value > filter.GiaMax.Value)
            {
                throw new BusinessException("Giá tối thiểu không được lớn hơn giá tối đa.", 400);
            }

            string? normalizedTrangThai = null;
            if (!string.IsNullOrWhiteSpace(filter.TrangThai))
            {
                normalizedTrangThai = NormalizeTrangThai(filter.TrangThai);
            }

            var conditions = new List<string>();
            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                conditions.Add(@"(
                    nd.ho_ten LIKE @kw
                    OR nd.ten_dang_nhap LIKE @kw
                    OR nd.so_dien_thoai LIKE @kw
                    OR pt.chuyen_mon LIKE @kw
                )");
            }
            if (normalizedTrangThai is not null)
            {
                conditions.Add("pt.trang_thai = @trangThai");
            }
            if (filter.GiaMin.HasValue)
            {
                conditions.Add("pt.gia_thue_theo_gio >= @giaMin");
            }
            if (filter.GiaMax.HasValue)
            {
                conditions.Add("pt.gia_thue_theo_gio <= @giaMax");
            }

            var whereClause = conditions.Count > 0
                ? "WHERE " + string.Join(" AND ", conditions)
                : string.Empty;

            void BindFilters(SqlCommand cmd)
            {
                if (!string.IsNullOrWhiteSpace(filter.Keyword))
                {
                    cmd.Parameters.Add("@kw", SqlDbType.NVarChar, 160).Value = $"%{filter.Keyword.Trim()}%";
                }
                if (normalizedTrangThai is not null)
                {
                    cmd.Parameters.Add("@trangThai", SqlDbType.VarChar, 20).Value = normalizedTrangThai;
                }
                if (filter.GiaMin.HasValue)
                {
                    AddDecimalParam(cmd, "@giaMin", filter.GiaMin.Value);
                }
                if (filter.GiaMax.HasValue)
                {
                    AddDecimalParam(cmd, "@giaMax", filter.GiaMax.Value);
                }
            }

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            var countSql = $@"
                SELECT COUNT(*)
                FROM huan_luyen_vien pt
                INNER JOIN nguoi_dung nd ON pt.ma_nguoi_dung = nd.ma_nguoi_dung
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
                ORDER BY pt.ma_pt DESC
                OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";

            var items = new List<HuanLuyenVienDto>();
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

            return new PagedResult<HuanLuyenVienDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<HuanLuyenVienDto> GetByIdAsync(int maPt)
        {
            var sql = $"{BaseSelectSql} WHERE pt.ma_pt = @maPt;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maPt", SqlDbType.Int).Value = maPt;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy huấn luyện viên có mã = {maPt}.", 404);
            }

            return MapToDto(reader);
        }

        public async Task<HuanLuyenVienDto> CreateAsync(CreateHuanLuyenVienRequest req)
        {
            var trangThai = NormalizeTrangThai(req.TrangThai);

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                // 1. Kiểm tra tài khoản tồn tại và đúng vai trò PT
                string? vaiTro;
                const string checkUserSql = "SELECT vai_tro FROM nguoi_dung WHERE ma_nguoi_dung = @maNguoiDung;";
                await using (var cmd = new SqlCommand(checkUserSql, conn, tx))
                {
                    cmd.Parameters.Add("@maNguoiDung", SqlDbType.Int).Value = req.MaNguoiDung;
                    var result = await cmd.ExecuteScalarAsync();
                    if (result is null || result == DBNull.Value)
                    {
                        throw new BusinessException($"Không tìm thấy tài khoản có mã = {req.MaNguoiDung}.", 404);
                    }
                    vaiTro = result.ToString();
                }

                if (!string.Equals(vaiTro, "PT", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BusinessException("Chỉ có thể tạo hồ sơ huấn luyện viên cho tài khoản có vai trò PT.", 400);
                }

                // 2. Chặn tạo trùng hồ sơ PT cho cùng 1 tài khoản
                const string checkExistsSql = "SELECT COUNT(1) FROM huan_luyen_vien WHERE ma_nguoi_dung = @maNguoiDung;";
                await using (var cmd = new SqlCommand(checkExistsSql, conn, tx))
                {
                    cmd.Parameters.Add("@maNguoiDung", SqlDbType.Int).Value = req.MaNguoiDung;
                    if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0)
                    {
                        throw new BusinessException("Tài khoản này đã có hồ sơ huấn luyện viên.", 409);
                    }
                }

                // 3. Thêm mới hồ sơ huấn luyện viên
                const string insertSql = @"
                    INSERT INTO huan_luyen_vien (ma_nguoi_dung, chuyen_mon, so_nam_kinh_nghiem, gia_thue_theo_gio, trang_thai)
                    VALUES (@maNguoiDung, @chuyenMon, @soNamKinhNghiem, @giaThueTheoGio, @trangThai);
                    SELECT CAST(SCOPE_IDENTITY() AS INT);";

                int newId;
                await using (var cmd = new SqlCommand(insertSql, conn, tx))
                {
                    cmd.Parameters.Add("@maNguoiDung", SqlDbType.Int).Value = req.MaNguoiDung;
                    cmd.Parameters.Add("@chuyenMon", SqlDbType.NVarChar, 150).Value = req.ChuyenMon.Trim();
                    cmd.Parameters.Add("@soNamKinhNghiem", SqlDbType.Int).Value = req.SoNamKinhNghiem;
                    AddDecimalParam(cmd, "@giaThueTheoGio", req.GiaThueTheoGio);
                    cmd.Parameters.Add("@trangThai", SqlDbType.VarChar, 20).Value = trangThai;

                    newId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                await tx.CommitAsync();
                return await GetByIdAsync(newId);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                await tx.RollbackAsync();
                throw new BusinessException("Tài khoản này đã có hồ sơ huấn luyện viên.", 409);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<HuanLuyenVienDto> UpdateAsync(int maPt, UpdateHuanLuyenVienRequest req)
        {
            var trangThai = NormalizeTrangThai(req.TrangThai);

            const string sql = @"
                UPDATE huan_luyen_vien
                SET chuyen_mon = @chuyenMon,
                    so_nam_kinh_nghiem = @soNamKinhNghiem,
                    gia_thue_theo_gio = @giaThueTheoGio,
                    trang_thai = @trangThai
                WHERE ma_pt = @maPt;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maPt", SqlDbType.Int).Value = maPt;
            cmd.Parameters.Add("@chuyenMon", SqlDbType.NVarChar, 150).Value = req.ChuyenMon.Trim();
            cmd.Parameters.Add("@soNamKinhNghiem", SqlDbType.Int).Value = req.SoNamKinhNghiem;
            AddDecimalParam(cmd, "@giaThueTheoGio", req.GiaThueTheoGio);
            cmd.Parameters.Add("@trangThai", SqlDbType.VarChar, 20).Value = trangThai;

            var affected = await cmd.ExecuteNonQueryAsync();
            if (affected == 0)
            {
                throw new BusinessException($"Không tìm thấy huấn luyện viên có mã = {maPt}.", 404);
            }

            return await GetByIdAsync(maPt);
        }

        public async Task<HuanLuyenVienDto> SetTrangThaiAsync(int maPt, string trangThai)
        {
            var normalized = NormalizeTrangThai(trangThai);

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            string? currentTrangThai;
            const string getSql = "SELECT trang_thai FROM huan_luyen_vien WHERE ma_pt = @maPt;";
            await using (var getCmd = new SqlCommand(getSql, conn))
            {
                getCmd.Parameters.Add("@maPt", SqlDbType.Int).Value = maPt;
                var result = await getCmd.ExecuteScalarAsync();
                if (result is null || result == DBNull.Value)
                {
                    throw new BusinessException($"Không tìm thấy huấn luyện viên có mã = {maPt}.", 404);
                }
                currentTrangThai = result.ToString();
            }

            if (string.Equals(currentTrangThai, normalized, StringComparison.OrdinalIgnoreCase))
            {
                throw new BusinessException($"Huấn luyện viên hiện đã ở trạng thái {normalized}.", 409);
            }

            const string updateSql = @"
                UPDATE huan_luyen_vien
                SET trang_thai = @trangThai
                WHERE ma_pt = @maPt;";

            await using (var updateCmd = new SqlCommand(updateSql, conn))
            {
                updateCmd.Parameters.Add("@maPt", SqlDbType.Int).Value = maPt;
                updateCmd.Parameters.Add("@trangThai", SqlDbType.VarChar, 20).Value = normalized;
                await updateCmd.ExecuteNonQueryAsync();
            }

            return await GetByIdAsync(maPt);
        }

        private static string NormalizeTrangThai(string raw)
        {
            var value = raw.Trim().ToUpperInvariant();
            if (!AllowedTrangThai.Contains(value))
            {
                throw new BusinessException(
                    "Trạng thái không hợp lệ. Chỉ nhận SAN_SANG, DANG_BAN hoặc NGHI_VIEC.", 400);
            }
            return value;
        }

        private static void AddDecimalParam(SqlCommand cmd, string name, decimal value)
        {
            var param = cmd.Parameters.Add(name, SqlDbType.Decimal);
            param.Precision = 12;
            param.Scale = 2;
            param.Value = value;
        }

        private static HuanLuyenVienDto MapToDto(SqlDataReader reader)
        {
            var ordHoTen = reader.GetOrdinal("ho_ten");
            var ordSdt = reader.GetOrdinal("so_dien_thoai");
            var ordEmail = reader.GetOrdinal("email");
            var ordKinhNghiem = reader.GetOrdinal("so_nam_kinh_nghiem");
            var ordTrangThai = reader.GetOrdinal("trang_thai");
            var ordNgayTao = reader.GetOrdinal("ngay_tao");

            return new HuanLuyenVienDto
            {
                MaPt = reader.GetInt32(reader.GetOrdinal("ma_pt")),
                MaNguoiDung = reader.GetInt32(reader.GetOrdinal("ma_nguoi_dung")),
                TenDangNhap = reader.GetString(reader.GetOrdinal("ten_dang_nhap")),
                HoTen = reader.IsDBNull(ordHoTen) ? string.Empty : reader.GetString(ordHoTen),
                SoDienThoai = reader.IsDBNull(ordSdt) ? string.Empty : reader.GetString(ordSdt),
                Email = reader.IsDBNull(ordEmail) ? string.Empty : reader.GetString(ordEmail),
                TrangThaiHoatDong = reader.GetBoolean(reader.GetOrdinal("trang_thai_hoat_dong")),
                ChuyenMon = reader.GetString(reader.GetOrdinal("chuyen_mon")),
                SoNamKinhNghiem = reader.IsDBNull(ordKinhNghiem) ? 0 : reader.GetInt32(ordKinhNghiem),
                GiaThueTheoGio = reader.GetDecimal(reader.GetOrdinal("gia_thue_theo_gio")),
                TrangThai = reader.IsDBNull(ordTrangThai) ? "SAN_SANG" : reader.GetString(ordTrangThai),
                NgayTao = reader.IsDBNull(ordNgayTao) ? DateTime.MinValue : reader.GetDateTime(ordNgayTao)
            };
        }
    }
}
