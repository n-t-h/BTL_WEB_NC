using System.Data;
using System.Security.Cryptography;
using API_Code.Features.GoiDichVu;
using Microsoft.Data.SqlClient;

namespace API_Code.Features.HoaDon
{
    public class HoaDonService
    {
        private readonly string _connectionString;
        private const decimal MaxAmount = 9999999999.99m;

        private static readonly HashSet<string> AllowedTrangThai = new(StringComparer.OrdinalIgnoreCase)
        {
            "CHUA_THANH_TOAN",
            "DA_THANH_TOAN",
            "DA_HUY"
        };

        private const string BaseSelectSql = @"
            SELECT
                hd.ma_hoa_don,
                hd.so_hoa_don,
                hd.ma_hoi_vien,
                hv.ma_the_code,
                nd.ho_ten AS ten_hoi_vien,
                hd.ma_the_tap,
                ttap.trang_thai AS trang_thai_the_tap,
                ttap.ngay_bat_dau AS ngay_bat_dau_the,
                ttap.ngay_het_han AS ngay_het_han_the,
                hd.tong_tien_goc,
                hd.giam_gia,
                hd.thanh_tien,
                ISNULL(tt.tong_da_tra, 0) AS so_tien_da_tra,
                hd.trang_thai_thanh_toan,
                hd.ngay_tao
            FROM hoa_don hd
            INNER JOIN hoi_vien hv ON hd.ma_hoi_vien = hv.ma_hoi_vien
            INNER JOIN nguoi_dung nd ON hv.ma_nguoi_dung = nd.ma_nguoi_dung
            INNER JOIN the_tap ttap ON hd.ma_the_tap = ttap.ma_the_tap
            LEFT JOIN (
                SELECT ma_hoa_don, SUM(so_tien_da_tra) AS tong_da_tra
                FROM thanh_toan
                GROUP BY ma_hoa_don
            ) tt ON hd.ma_hoa_don = tt.ma_hoa_don";

        public HoaDonService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Không tìm thấy chuỗi kết nối 'DefaultConnection'.");
        }

        public async Task<PagedResult<HoaDonDto>> GetAllAsync(HoaDonFilterRequest filter)
        {
            var page = filter.Page < 1 ? 1 : filter.Page;
            var pageSize = filter.PageSize < 1 ? 20 : (filter.PageSize > 100 ? 100 : filter.PageSize);
            var offset = (page - 1) * pageSize;

            if (filter.TuNgay.HasValue && filter.DenNgay.HasValue && filter.TuNgay.Value > filter.DenNgay.Value)
            {
                throw new BusinessException("Từ ngày không được lớn hơn đến ngày.", 400);
            }

            string? normalizedTrangThai = null;
            if (!string.IsNullOrWhiteSpace(filter.TrangThaiThanhToan))
            {
                normalizedTrangThai = filter.TrangThaiThanhToan.Trim().ToUpperInvariant();
                if (!AllowedTrangThai.Contains(normalizedTrangThai))
                {
                    throw new BusinessException(
                        "Trạng thái thanh toán không hợp lệ. Chỉ nhận CHUA_THANH_TOAN, DA_THANH_TOAN hoặc DA_HUY.", 400);
                }
            }

            var conditions = new List<string>();
            if (filter.MaHoiVien.HasValue)
            {
                conditions.Add("hd.ma_hoi_vien = @maHoiVien");
            }
            if (filter.MaTheTap.HasValue)
            {
                conditions.Add("hd.ma_the_tap = @maTheTap");
            }
            if (normalizedTrangThai is not null)
            {
                conditions.Add("hd.trang_thai_thanh_toan = @trangThaiThanhToan");
            }
            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                conditions.Add(@"(
                    hd.so_hoa_don LIKE @kw
                    OR hv.ma_the_code LIKE @kw
                    OR nd.ho_ten LIKE @kw
                )");
            }
            if (filter.TuNgay.HasValue)
            {
                conditions.Add("hd.ngay_tao >= @tuNgay");
            }
            if (filter.DenNgay.HasValue && filter.DenNgay.Value < DateOnly.MaxValue)
            {
                conditions.Add("hd.ngay_tao < @denNgayNext");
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
                if (filter.MaTheTap.HasValue)
                {
                    cmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = filter.MaTheTap.Value;
                }
                if (normalizedTrangThai is not null)
                {
                    cmd.Parameters.Add("@trangThaiThanhToan", SqlDbType.VarChar, 20).Value = normalizedTrangThai;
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
                FROM hoa_don hd
                INNER JOIN hoi_vien hv ON hd.ma_hoi_vien = hv.ma_hoi_vien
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
                ORDER BY hd.ngay_tao DESC, hd.ma_hoa_don DESC
                OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";

            var items = new List<HoaDonDto>();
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

            return new PagedResult<HoaDonDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<HoaDonDto> GetByIdAsync(int maHoaDon)
        {
            var sql = $"{BaseSelectSql} WHERE hd.ma_hoa_don = @maHoaDon;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maHoaDon", SqlDbType.Int).Value = maHoaDon;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy hóa đơn có mã = {maHoaDon}.", 404);
            }

            return MapToDto(reader);
        }

        public async Task<HoaDonDto> CreateAsync(CreateHoaDonRequest req)
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            string soHoaDon = string.Empty;
            try
            {
                await EnsureMemberActiveAsync(conn, tx, req.MaHoiVien);
                var donGiaGoi = await ValidateAndGetPackagePriceAsync(conn, tx, req.MaHoiVien, req.MaTheTap);
                await EnsureNoOpenInvoiceForCardAsync(conn, tx, req.MaTheTap);

                var tongTienGoc = req.TongTienGoc ?? donGiaGoi;
                var thanhTien = ValidateAndComputeTotal(tongTienGoc, req.GiamGia);

                if (!string.IsNullOrWhiteSpace(req.SoHoaDon))
                {
                    soHoaDon = req.SoHoaDon.Trim().ToUpperInvariant();
                    if (soHoaDon.Length > 30)
                    {
                        throw new BusinessException("Số hóa đơn tối đa 30 ký tự.", 400);
                    }
                    await EnsureInvoiceNumberUniqueAsync(conn, tx, soHoaDon);
                }
                else
                {
                    soHoaDon = await GenerateUniqueSoHoaDonAsync(conn, tx);
                }

                const string insertSql = @"
                    INSERT INTO hoa_don (
                        so_hoa_don,
                        ma_hoi_vien,
                        ma_the_tap,
                        tong_tien_goc,
                        giam_gia,
                        thanh_tien,
                        trang_thai_thanh_toan
                    )
                    VALUES (
                        @soHoaDon,
                        @maHoiVien,
                        @maTheTap,
                        @tongTienGoc,
                        @giamGia,
                        @thanhTien,
                        'CHUA_THANH_TOAN'
                    );
                    SELECT CAST(SCOPE_IDENTITY() AS INT);";

                int newId;
                await using (var cmd = new SqlCommand(insertSql, conn, tx))
                {
                    cmd.Parameters.Add("@soHoaDon", SqlDbType.VarChar, 30).Value = soHoaDon;
                    cmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = req.MaHoiVien;
                    cmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = req.MaTheTap;
                    AddDecimalParam(cmd, "@tongTienGoc", tongTienGoc);
                    AddDecimalParam(cmd, "@giamGia", req.GiamGia);
                    AddDecimalParam(cmd, "@thanhTien", thanhTien);

                    newId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                await tx.CommitAsync();
                return await GetByIdAsync(newId);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                await tx.RollbackAsync();
                throw new BusinessException($"Số hóa đơn '{soHoaDon}' đã tồn tại.", 409);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<HoaDonDto> UpdateAsync(int maHoaDon, UpdateHoaDonRequest req)
        {
            if (!req.TongTienGoc.HasValue)
            {
                throw new BusinessException("Vui lòng nhập tổng tiền gốc.", 400);
            }

            var thanhTien = ValidateAndComputeTotal(req.TongTienGoc.Value, req.GiamGia);

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                var trangThai = await GetInvoiceStatusForUpdateAsync(conn, tx, maHoaDon);
                if (trangThai != "CHUA_THANH_TOAN")
                {
                    throw new BusinessException(
                        $"Chỉ có thể chỉnh sửa hóa đơn đang ở trạng thái CHUA_THANH_TOAN (hiện tại: {trangThai}).", 409);
                }

                var tongDaTra = await GetTotalPaidAsync(conn, tx, maHoaDon);
                if (tongDaTra > 0)
                {
                    throw new BusinessException(
                        $"Hóa đơn đã phát sinh giao dịch thanh toán ({tongDaTra:N0}), không thể chỉnh sửa số tiền.", 409);
                }

                const string updateSql = @"
                    UPDATE hoa_don
                    SET tong_tien_goc = @tongTienGoc,
                        giam_gia = @giamGia,
                        thanh_tien = @thanhTien
                    WHERE ma_hoa_don = @maHoaDon;";

                await using (var cmd = new SqlCommand(updateSql, conn, tx))
                {
                    cmd.Parameters.Add("@maHoaDon", SqlDbType.Int).Value = maHoaDon;
                    AddDecimalParam(cmd, "@tongTienGoc", req.TongTienGoc.Value);
                    AddDecimalParam(cmd, "@giamGia", req.GiamGia);
                    AddDecimalParam(cmd, "@thanhTien", thanhTien);

                    await cmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return await GetByIdAsync(maHoaDon);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<HoaDonDto> HuyHoaDonAsync(int maHoaDon)
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                var trangThai = await GetInvoiceStatusForUpdateAsync(conn, tx, maHoaDon);
                if (trangThai == "DA_THANH_TOAN")
                {
                    throw new BusinessException("Không thể hủy hóa đơn đã thanh toán.", 409);
                }
                if (trangThai == "DA_HUY")
                {
                    throw new BusinessException("Hóa đơn này đã được hủy trước đó.", 409);
                }

                var tongDaTra = await GetTotalPaidAsync(conn, tx, maHoaDon);
                if (tongDaTra > 0)
                {
                    throw new BusinessException(
                        $"Không thể hủy hóa đơn đã phát sinh giao dịch thanh toán ({tongDaTra:N0}).", 409);
                }

                const string updateSql = @"
                    UPDATE hoa_don
                    SET trang_thai_thanh_toan = 'DA_HUY'
                    WHERE ma_hoa_don = @maHoaDon;";

                await using (var cmd = new SqlCommand(updateSql, conn, tx))
                {
                    cmd.Parameters.Add("@maHoaDon", SqlDbType.Int).Value = maHoaDon;
                    await cmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return await GetByIdAsync(maHoaDon);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        private static decimal ValidateAndComputeTotal(decimal tongTienGoc, decimal giamGia)
        {
            if (tongTienGoc < 0 || tongTienGoc > MaxAmount)
            {
                throw new BusinessException($"Tổng tiền gốc phải từ 0 đến {MaxAmount:N2}.", 400);
            }
            if (giamGia < 0 || giamGia > MaxAmount)
            {
                throw new BusinessException($"Số tiền giảm giá phải từ 0 đến {MaxAmount:N2}.", 400);
            }
            if (decimal.Round(tongTienGoc, 2) != tongTienGoc || decimal.Round(giamGia, 2) != giamGia)
            {
                throw new BusinessException("Số tiền chỉ được có tối đa 2 chữ số thập phân.", 400);
            }
            if (giamGia > tongTienGoc)
            {
                throw new BusinessException("Số tiền giảm giá không được lớn hơn tổng tiền gốc.", 400);
            }

            return tongTienGoc - giamGia;
        }

        private static void AddDecimalParam(SqlCommand cmd, string name, decimal value)
        {
            var param = cmd.Parameters.Add(name, SqlDbType.Decimal);
            param.Precision = 12;
            param.Scale = 2;
            param.Value = value;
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
                throw new BusinessException("Tài khoản hội viên hiện đang bị khóa, không thể lập hóa đơn.", 409);
            }
        }

        private static async Task<decimal> ValidateAndGetPackagePriceAsync(
            SqlConnection conn,
            SqlTransaction tx,
            int maHoiVien,
            int maTheTap)
        {
            const string sql = @"
                SELECT ttap.ma_hoi_vien, ttap.trang_thai, gdv.don_gia
                FROM the_tap ttap WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN goi_dich_vu gdv ON ttap.ma_goi = gdv.ma_goi
                WHERE ttap.ma_the_tap = @maTheTap;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = maTheTap;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy thẻ tập có mã = {maTheTap}.", 404);
            }

            var cardOwner = reader.GetInt32(reader.GetOrdinal("ma_hoi_vien"));
            var ordTrangThai = reader.GetOrdinal("trang_thai");
            var cardStatus = reader.IsDBNull(ordTrangThai)
                ? string.Empty
                : reader.GetString(ordTrangThai).Trim().ToUpperInvariant();
            var donGia = reader.GetDecimal(reader.GetOrdinal("don_gia"));

            if (cardOwner != maHoiVien)
            {
                throw new BusinessException("Thẻ tập được chọn không thuộc về hội viên này.", 400);
            }
            if (cardStatus == "HET_HAN")
            {
                throw new BusinessException("Thẻ tập đã hết hạn, vui lòng gia hạn hoặc tạo thẻ mới trước khi lập hóa đơn.", 409);
            }

            return donGia;
        }

        private static async Task EnsureNoOpenInvoiceForCardAsync(
            SqlConnection conn,
            SqlTransaction tx,
            int maTheTap)
        {
            const string sql = @"
                SELECT COUNT(1)
                FROM hoa_don WITH (UPDLOCK, HOLDLOCK)
                WHERE ma_the_tap = @maTheTap
                  AND trang_thai_thanh_toan = 'CHUA_THANH_TOAN';";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = maTheTap;

            if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0)
            {
                throw new BusinessException(
                    "Thẻ tập này đang có hóa đơn chưa thanh toán, vui lòng thanh toán hoặc hủy hóa đơn cũ trước.", 409);
            }
        }

        private static async Task EnsureInvoiceNumberUniqueAsync(
            SqlConnection conn,
            SqlTransaction tx,
            string soHoaDon)
        {
            const string sql = @"
                SELECT COUNT(1)
                FROM hoa_don WITH (UPDLOCK, HOLDLOCK)
                WHERE so_hoa_don = @soHoaDon;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@soHoaDon", SqlDbType.VarChar, 30).Value = soHoaDon;

            if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0)
            {
                throw new BusinessException($"Số hóa đơn '{soHoaDon}' đã tồn tại.", 409);
            }
        }

        private static async Task<string> GenerateUniqueSoHoaDonAsync(SqlConnection conn, SqlTransaction tx)
        {
            var datePart = DateTime.Now.ToString("yyyyMMdd");
            const string checkSql = @"
                SELECT COUNT(1)
                FROM hoa_don WITH (UPDLOCK, HOLDLOCK)
                WHERE so_hoa_don = @soHoaDon;";

            for (var i = 0; i < 10; i++)
            {
                var suffix = Convert.ToHexString(RandomNumberGenerator.GetBytes(3));
                var candidate = $"HD-{datePart}-{suffix}";

                await using var cmd = new SqlCommand(checkSql, conn, tx);
                cmd.Parameters.Add("@soHoaDon", SqlDbType.VarChar, 30).Value = candidate;

                if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 0)
                {
                    return candidate;
                }
            }

            throw new BusinessException("Không thể sinh số hóa đơn tự động, vui lòng thử lại.", 500);
        }

        private static async Task<string> GetInvoiceStatusForUpdateAsync(
            SqlConnection conn,
            SqlTransaction tx,
            int maHoaDon)
        {
            const string sql = @"
                SELECT trang_thai_thanh_toan
                FROM hoa_don WITH (UPDLOCK, HOLDLOCK)
                WHERE ma_hoa_don = @maHoaDon;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maHoaDon", SqlDbType.Int).Value = maHoaDon;

            var result = await cmd.ExecuteScalarAsync();
            if (result is null)
            {
                throw new BusinessException($"Không tìm thấy hóa đơn có mã = {maHoaDon}.", 404);
            }

            return result == DBNull.Value
                ? "CHUA_THANH_TOAN"
                : result.ToString()!.Trim().ToUpperInvariant();
        }

        private static async Task<decimal> GetTotalPaidAsync(
            SqlConnection conn,
            SqlTransaction tx,
            int maHoaDon)
        {
            const string sql = @"
                SELECT ISNULL(SUM(so_tien_da_tra), 0)
                FROM thanh_toan WITH (UPDLOCK, HOLDLOCK)
                WHERE ma_hoa_don = @maHoaDon;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maHoaDon", SqlDbType.Int).Value = maHoaDon;

            return Convert.ToDecimal(await cmd.ExecuteScalarAsync());
        }

        private static HoaDonDto MapToDto(SqlDataReader reader)
        {
            var tongTienGoc = reader.GetDecimal(reader.GetOrdinal("tong_tien_goc"));
            var giamGia = reader.GetDecimal(reader.GetOrdinal("giam_gia"));
            var thanhTien = reader.GetDecimal(reader.GetOrdinal("thanh_tien"));
            var soTienDaTra = reader.GetDecimal(reader.GetOrdinal("so_tien_da_tra"));
            var ordTrangThaiThe = reader.GetOrdinal("trang_thai_the_tap");
            var ordTrangThaiHd = reader.GetOrdinal("trang_thai_thanh_toan");
            var ordNgayTao = reader.GetOrdinal("ngay_tao");

            return new HoaDonDto
            {
                MaHoaDon = reader.GetInt32(reader.GetOrdinal("ma_hoa_don")),
                SoHoaDon = reader.GetString(reader.GetOrdinal("so_hoa_don")),
                MaHoiVien = reader.GetInt32(reader.GetOrdinal("ma_hoi_vien")),
                MaTheCode = reader.GetString(reader.GetOrdinal("ma_the_code")),
                TenHoiVien = reader.GetString(reader.GetOrdinal("ten_hoi_vien")),
                MaTheTap = reader.GetInt32(reader.GetOrdinal("ma_the_tap")),
                TrangThaiTheTap = reader.IsDBNull(ordTrangThaiThe) ? string.Empty : reader.GetString(ordTrangThaiThe),
                NgayBatDauThe = DateOnly.FromDateTime(reader.GetDateTime(reader.GetOrdinal("ngay_bat_dau_the"))),
                NgayHetHanThe = DateOnly.FromDateTime(reader.GetDateTime(reader.GetOrdinal("ngay_het_han_the"))),
                TongTienGoc = tongTienGoc,
                GiamGia = giamGia,
                ThanhTien = thanhTien,
                SoTienDaTra = soTienDaTra,
                SoTienConLai = thanhTien > soTienDaTra ? thanhTien - soTienDaTra : 0m,
                TrangThaiThanhToan = reader.IsDBNull(ordTrangThaiHd)
                    ? "CHUA_THANH_TOAN"
                    : reader.GetString(ordTrangThaiHd),
                NgayTao = reader.IsDBNull(ordNgayTao) ? DateTime.MinValue : reader.GetDateTime(ordNgayTao)
            };
        }
    }
}