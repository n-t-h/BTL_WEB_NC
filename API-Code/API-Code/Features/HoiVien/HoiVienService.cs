using System.Data;
using API_Code.Features.GoiDichVu;
using Microsoft.Data.SqlClient;

namespace API_Code.Features.HoiVien
{
    public class HoiVienService
    {
        private readonly string _connectionString;

        private const string BaseSelectSql = @"
            SELECT
                hv.ma_hoi_vien,
                hv.ma_nguoi_dung,
                nd.ten_dang_nhap,
                nd.ho_ten,
                nd.so_dien_thoai,
                nd.email,
                nd.trang_thai_hoat_dong,
                hv.ma_the_code,
                hv.ma_qr_token,
                hv.ngay_sinh,
                hv.gioi_tinh,
                hv.lien_he_khan_cap,
                nd.ngay_tao
            FROM hoi_vien hv
            INNER JOIN nguoi_dung nd ON hv.ma_nguoi_dung = nd.ma_nguoi_dung";

        public HoiVienService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Không tìm thấy chuỗi kết nối 'DefaultConnection'.");
        }

        public async Task<PagedResult<HoiVienDto>> GetAllAsync(HoiVienFilterRequest filter)
        {
            var page = filter.Page < 1 ? 1 : filter.Page;
            var pageSize = filter.PageSize < 1 ? 20 : (filter.PageSize > 100 ? 100 : filter.PageSize);
            var offset = (page - 1) * pageSize;

            var conditions = new List<string>();
            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                conditions.Add(@"(
                    hv.ma_the_code LIKE @kw
                    OR nd.ho_ten LIKE @kw
                    OR nd.ten_dang_nhap LIKE @kw
                    OR nd.so_dien_thoai LIKE @kw
                    OR nd.email LIKE @kw
                )");
            }

            if (filter.TrangThaiHoatDong.HasValue)
            {
                conditions.Add("nd.trang_thai_hoat_dong = @trangThai");
            }

            var whereClause = conditions.Count > 0
                ? "WHERE " + string.Join(" AND ", conditions)
                : string.Empty;

            void BindFilters(SqlCommand cmd)
            {
                if (!string.IsNullOrWhiteSpace(filter.Keyword))
                {
                    cmd.Parameters.Add("@kw", SqlDbType.NVarChar, 120).Value = $"%{filter.Keyword.Trim()}%";
                }

                if (filter.TrangThaiHoatDong.HasValue)
                {
                    cmd.Parameters.Add("@trangThai", SqlDbType.Bit).Value = filter.TrangThaiHoatDong.Value;
                }
            }

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            var countSql = $@"
                SELECT COUNT(*)
                FROM hoi_vien hv
                INNER JOIN nguoi_dung nd ON hv.ma_nguoi_dung = nd.ma_nguoi_dung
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
                ORDER BY hv.ma_hoi_vien DESC
                OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";

            var items = new List<HoiVienDto>();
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

            return new PagedResult<HoiVienDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<HoiVienDto> GetByIdAsync(int maHoiVien)
        {
            var sql = $"{BaseSelectSql} WHERE hv.ma_hoi_vien = @maHoiVien;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = maHoiVien;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy hội viên có mã = {maHoiVien}.", 404);
            }

            return MapToDto(reader);
        }

        public async Task<HoiVienDto> GetByMaTheCodeAsync(string maTheCode)
        {
            if (string.IsNullOrWhiteSpace(maTheCode))
            {
                throw new BusinessException("Vui lòng nhập mã thẻ hội viên.", 400);
            }

            var sql = $"{BaseSelectSql} WHERE hv.ma_the_code = @maTheCode;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maTheCode", SqlDbType.VarChar, 20).Value = maTheCode.Trim().ToUpperInvariant();

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy hội viên có mã thẻ '{maTheCode.Trim()}'.", 404);
            }

            return MapToDto(reader);
        }

        public async Task<HoiVienDto> GetByQrTokenAsync(string maQrToken)
        {
            if (string.IsNullOrWhiteSpace(maQrToken))
            {
                throw new BusinessException("Vui lòng nhập mã QR token.", 400);
            }

            var sql = $"{BaseSelectSql} WHERE hv.ma_qr_token = @maQrToken;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maQrToken", SqlDbType.VarChar, 100).Value = maQrToken.Trim();

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException("Không tìm thấy hội viên khớp với mã QR này.", 404);
            }

            return MapToDto(reader);
        }

        public async Task<HoiVienDto> CreateAsync(CreateHoiVienRequest req)
        {
            ValidateNgaySinh(req.NgaySinh);

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                // 1. Kiểm tra tài khoản tồn tại và đúng vai trò HOI_VIEN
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

                if (!string.Equals(vaiTro, "HOI_VIEN", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BusinessException("Chỉ có thể tạo hồ sơ hội viên cho tài khoản có vai trò HOI_VIEN.", 400);
                }

                // 2. Chặn tạo trùng hồ sơ cho cùng 1 tài khoản
                const string checkExistsSql = "SELECT COUNT(1) FROM hoi_vien WHERE ma_nguoi_dung = @maNguoiDung;";
                await using (var cmd = new SqlCommand(checkExistsSql, conn, tx))
                {
                    cmd.Parameters.Add("@maNguoiDung", SqlDbType.Int).Value = req.MaNguoiDung;
                    if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0)
                    {
                        throw new BusinessException("Tài khoản này đã có hồ sơ hội viên.", 409);
                    }
                }

                // 3. Xử lý mã thẻ (nhập tay hoặc tự sinh HV-YYYY-xxx)
                string maTheCode;
                if (!string.IsNullOrWhiteSpace(req.MaTheCode))
                {
                    maTheCode = req.MaTheCode.Trim().ToUpperInvariant();
                    if (await ExistsMaTheCodeAsync(conn, tx, maTheCode))
                    {
                        throw new BusinessException($"Mã thẻ '{maTheCode}' đã tồn tại.", 409);
                    }
                }
                else
                {
                    maTheCode = await GenerateNextMaTheCodeAsync(conn, tx);
                }

                var maQrToken = Guid.NewGuid().ToString("N");

                // 4. Thêm mới hồ sơ hội viên
                const string insertSql = @"
                    INSERT INTO hoi_vien (ma_nguoi_dung, ma_the_code, ma_qr_token, ngay_sinh, gioi_tinh, lien_he_khan_cap)
                    VALUES (@maNguoiDung, @maTheCode, @maQrToken, @ngaySinh, @gioiTinh, @lienHeKhanCap);
                    SELECT CAST(SCOPE_IDENTITY() AS INT);";

                int newId;
                await using (var cmd = new SqlCommand(insertSql, conn, tx))
                {
                    cmd.Parameters.Add("@maNguoiDung", SqlDbType.Int).Value = req.MaNguoiDung;
                    cmd.Parameters.Add("@maTheCode", SqlDbType.VarChar, 20).Value = maTheCode;
                    cmd.Parameters.Add("@maQrToken", SqlDbType.VarChar, 100).Value = maQrToken;
                    cmd.Parameters.Add("@ngaySinh", SqlDbType.Date).Value = req.NgaySinh.HasValue
                        ? req.NgaySinh.Value.ToDateTime(TimeOnly.MinValue)
                        : DBNull.Value;
                    cmd.Parameters.Add("@gioiTinh", SqlDbType.VarChar, 10).Value = req.GioiTinh.Trim().ToUpperInvariant();
                    cmd.Parameters.Add("@lienHeKhanCap", SqlDbType.NVarChar, 100).Value =
                        string.IsNullOrWhiteSpace(req.LienHeKhanCap) ? DBNull.Value : req.LienHeKhanCap.Trim();

                    newId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                await tx.CommitAsync();
                return await GetByIdAsync(newId);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                await tx.RollbackAsync();
                throw new BusinessException("Dữ liệu bị trùng (tài khoản, mã thẻ hoặc mã QR đã tồn tại).", 409);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<HoiVienDto> UpdateAsync(int maHoiVien, UpdateHoiVienRequest req)
        {
            ValidateNgaySinh(req.NgaySinh);

            const string sql = @"
                UPDATE hoi_vien
                SET ngay_sinh = @ngaySinh,
                    gioi_tinh = @gioiTinh,
                    lien_he_khan_cap = @lienHeKhanCap
                WHERE ma_hoi_vien = @maHoiVien;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = maHoiVien;
            cmd.Parameters.Add("@ngaySinh", SqlDbType.Date).Value = req.NgaySinh.HasValue
                ? req.NgaySinh.Value.ToDateTime(TimeOnly.MinValue)
                : DBNull.Value;
            cmd.Parameters.Add("@gioiTinh", SqlDbType.VarChar, 10).Value = req.GioiTinh.Trim().ToUpperInvariant();
            cmd.Parameters.Add("@lienHeKhanCap", SqlDbType.NVarChar, 100).Value =
                string.IsNullOrWhiteSpace(req.LienHeKhanCap) ? DBNull.Value : req.LienHeKhanCap.Trim();

            var affected = await cmd.ExecuteNonQueryAsync();
            if (affected == 0)
            {
                throw new BusinessException($"Không tìm thấy hội viên có mã = {maHoiVien}.", 404);
            }

            return await GetByIdAsync(maHoiVien);
        }

        public async Task<HoiVienDto> RegenerateQrAsync(int maHoiVien)
        {
            var newQrToken = Guid.NewGuid().ToString("N");

            const string sql = @"
                UPDATE hoi_vien
                SET ma_qr_token = @maQrToken
                WHERE ma_hoi_vien = @maHoiVien;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = maHoiVien;
            cmd.Parameters.Add("@maQrToken", SqlDbType.VarChar, 100).Value = newQrToken;

            var affected = await cmd.ExecuteNonQueryAsync();
            if (affected == 0)
            {
                throw new BusinessException($"Không tìm thấy hội viên có mã = {maHoiVien}.", 404);
            }

            return await GetByIdAsync(maHoiVien);
        }

        private static void ValidateNgaySinh(DateOnly? ngaySinh)
        {
            if (ngaySinh.HasValue && ngaySinh.Value > DateOnly.FromDateTime(DateTime.Today))
            {
                throw new BusinessException("Ngày sinh không được lớn hơn ngày hiện tại.", 400);
            }
        }

        private static async Task<bool> ExistsMaTheCodeAsync(SqlConnection conn, SqlTransaction tx, string maTheCode)
        {
            const string sql = "SELECT COUNT(1) FROM hoi_vien WHERE ma_the_code = @maTheCode;";
            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maTheCode", SqlDbType.VarChar, 20).Value = maTheCode;
            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }

        private static async Task<string> GenerateNextMaTheCodeAsync(SqlConnection conn, SqlTransaction tx)
        {
            var prefix = $"HV-{DateTime.Today.Year}-";
            const string sql = @"
                SELECT ma_the_code
                FROM hoi_vien WITH (UPDLOCK, HOLDLOCK)
                WHERE ma_the_code LIKE @prefix + '%';";

            var maxNumber = 0;
            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@prefix", SqlDbType.VarChar, 20).Value = prefix;

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var code = reader.GetString(0);
                if (code.Length > prefix.Length && int.TryParse(code[prefix.Length..], out var num) && num > maxNumber)
                {
                    maxNumber = num;
                }
            }

            return $"{prefix}{maxNumber + 1:D3}";
        }

        private static HoiVienDto MapToDto(SqlDataReader reader)
        {
            var ordHoTen = reader.GetOrdinal("ho_ten");
            var ordSdt = reader.GetOrdinal("so_dien_thoai");
            var ordEmail = reader.GetOrdinal("email");
            var ordNgaySinh = reader.GetOrdinal("ngay_sinh");
            var ordGioiTinh = reader.GetOrdinal("gioi_tinh");
            var ordLienHe = reader.GetOrdinal("lien_he_khan_cap");
            var ordNgayTao = reader.GetOrdinal("ngay_tao");

            return new HoiVienDto
            {
                MaHoiVien = reader.GetInt32(reader.GetOrdinal("ma_hoi_vien")),
                MaNguoiDung = reader.GetInt32(reader.GetOrdinal("ma_nguoi_dung")),
                TenDangNhap = reader.GetString(reader.GetOrdinal("ten_dang_nhap")),
                HoTen = reader.IsDBNull(ordHoTen) ? string.Empty : reader.GetString(ordHoTen),
                SoDienThoai = reader.IsDBNull(ordSdt) ? string.Empty : reader.GetString(ordSdt),
                Email = reader.IsDBNull(ordEmail) ? string.Empty : reader.GetString(ordEmail),
                TrangThaiHoatDong = reader.GetBoolean(reader.GetOrdinal("trang_thai_hoat_dong")),
                MaTheCode = reader.GetString(reader.GetOrdinal("ma_the_code")),
                MaQrToken = reader.GetString(reader.GetOrdinal("ma_qr_token")),
                NgaySinh = reader.IsDBNull(ordNgaySinh)
                    ? null
                    : DateOnly.FromDateTime(reader.GetDateTime(ordNgaySinh)),
                GioiTinh = reader.IsDBNull(ordGioiTinh) ? "KHAC" : reader.GetString(ordGioiTinh),
                LienHeKhanCap = reader.IsDBNull(ordLienHe) ? null : reader.GetString(ordLienHe),
                NgayTao = reader.IsDBNull(ordNgayTao) ? DateTime.MinValue : reader.GetDateTime(ordNgayTao)
            };
        }
    }
}