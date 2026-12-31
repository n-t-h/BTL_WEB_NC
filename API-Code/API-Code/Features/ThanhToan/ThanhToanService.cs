using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using API_Code.Features.GoiDichVu;
using Microsoft.Data.SqlClient;

namespace API_Code.Features.ThanhToan
{
    public class ThanhToanService
    {
        private readonly string _connectionString;
        private const decimal MaxAmount = 9999999999.99m;

        private static readonly HashSet<string> AllowedHinhThuc = new(StringComparer.OrdinalIgnoreCase)
        {
            "TIEN_MAT",
            "CHUYEN_KHOAN",
            "VNPAY",
            "MOMO"
        };

        private const string BaseSelectSql = @"
            SELECT
                tt.ma_giao_dich,
                tt.ma_hoa_don,
                hd.so_hoa_don,
                hd.ma_hoi_vien,
                hv.ma_the_code,
                nd.ho_ten AS ten_hoi_vien,
                hd.ma_the_tap,
                ttap.trang_thai AS trang_thai_the_tap,
                hd.thanh_tien AS thanh_tien_hoa_don,
                hd.trang_thai_thanh_toan AS trang_thai_hoa_don,
                tt.so_tien_da_tra,
                tt.hinh_thuc_thanh_toan,
                tt.ma_tham_chieu_ngan_hang,
                tt.thoi_gian_thanh_toan
            FROM thanh_toan tt
            INNER JOIN hoa_don hd ON tt.ma_hoa_don = hd.ma_hoa_don
            INNER JOIN hoi_vien hv ON hd.ma_hoi_vien = hv.ma_hoi_vien
            INNER JOIN nguoi_dung nd ON hv.ma_nguoi_dung = nd.ma_nguoi_dung
            INNER JOIN the_tap ttap ON hd.ma_the_tap = ttap.ma_the_tap";

        public ThanhToanService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Không tìm thấy chuỗi kết nối 'DefaultConnection'.");
        }

        public async Task<PagedResult<ThanhToanDto>> GetAllAsync(ThanhToanFilterRequest filter)
        {
            var page = filter.Page < 1 ? 1 : filter.Page;
            var pageSize = filter.PageSize < 1 ? 20 : (filter.PageSize > 100 ? 100 : filter.PageSize);
            var offset = (page - 1) * pageSize;

            if (filter.TuNgay.HasValue && filter.DenNgay.HasValue && filter.TuNgay.Value > filter.DenNgay.Value)
            {
                throw new BusinessException("Từ ngày không được lớn hơn đến ngày.", 400);
            }

            string? normalizedHinhThuc = null;
            if (!string.IsNullOrWhiteSpace(filter.HinhThucThanhToan))
            {
                normalizedHinhThuc = filter.HinhThucThanhToan.Trim().ToUpperInvariant();
                if (!AllowedHinhThuc.Contains(normalizedHinhThuc))
                {
                    throw new BusinessException(
                        "Hình thức thanh toán không hợp lệ. Chỉ nhận TIEN_MAT, CHUYEN_KHOAN, VNPAY hoặc MOMO.", 400);
                }
            }

            var conditions = new List<string>();
            if (filter.MaHoaDon.HasValue)
            {
                conditions.Add("tt.ma_hoa_don = @maHoaDon");
            }
            if (filter.MaHoiVien.HasValue)
            {
                conditions.Add("hd.ma_hoi_vien = @maHoiVien");
            }
            if (normalizedHinhThuc is not null)
            {
                conditions.Add("tt.hinh_thuc_thanh_toan = @hinhThucThanhToan");
            }
            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                conditions.Add(@"(
                    hd.so_hoa_don LIKE @kw
                    OR tt.ma_tham_chieu_ngan_hang LIKE @kw
                    OR hv.ma_the_code LIKE @kw
                    OR nd.ho_ten LIKE @kw
                )");
            }
            if (filter.TuNgay.HasValue)
            {
                conditions.Add("tt.thoi_gian_thanh_toan >= @tuNgay");
            }
            if (filter.DenNgay.HasValue && filter.DenNgay.Value < DateOnly.MaxValue)
            {
                conditions.Add("tt.thoi_gian_thanh_toan < @denNgayNext");
            }

            var whereClause = conditions.Count > 0
                ? "WHERE " + string.Join(" AND ", conditions)
                : string.Empty;

            void BindFilters(SqlCommand cmd)
            {
                if (filter.MaHoaDon.HasValue)
                {
                    cmd.Parameters.Add("@maHoaDon", SqlDbType.Int).Value = filter.MaHoaDon.Value;
                }
                if (filter.MaHoiVien.HasValue)
                {
                    cmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = filter.MaHoiVien.Value;
                }
                if (normalizedHinhThuc is not null)
                {
                    cmd.Parameters.Add("@hinhThucThanhToan", SqlDbType.VarChar, 20).Value = normalizedHinhThuc;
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
                FROM thanh_toan tt
                INNER JOIN hoa_don hd ON tt.ma_hoa_don = hd.ma_hoa_don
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
                ORDER BY tt.thoi_gian_thanh_toan DESC, tt.ma_giao_dich DESC
                OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";

            var items = new List<ThanhToanDto>();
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

            return new PagedResult<ThanhToanDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<ThanhToanDto> GetByIdAsync(int maGiaoDich)
        {
            var sql = $"{BaseSelectSql} WHERE tt.ma_giao_dich = @maGiaoDich;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maGiaoDich", SqlDbType.Int).Value = maGiaoDich;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy giao dịch thanh toán có mã = {maGiaoDich}.", 404);
            }

            return MapToDto(reader);
        }

        public async Task<List<ThanhToanDto>> GetByHoaDonAsync(int maHoaDon)
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            const string checkSql = "SELECT COUNT(1) FROM hoa_don WHERE ma_hoa_don = @maHoaDon;";
            await using (var checkCmd = new SqlCommand(checkSql, conn))
            {
                checkCmd.Parameters.Add("@maHoaDon", SqlDbType.Int).Value = maHoaDon;
                if (Convert.ToInt32(await checkCmd.ExecuteScalarAsync()) == 0)
                {
                    throw new BusinessException($"Không tìm thấy hóa đơn có mã = {maHoaDon}.", 404);
                }
            }

            var sql = $@"
                {BaseSelectSql}
                WHERE tt.ma_hoa_don = @maHoaDon
                ORDER BY tt.thoi_gian_thanh_toan ASC, tt.ma_giao_dich ASC;";

            var items = new List<ThanhToanDto>();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maHoaDon", SqlDbType.Int).Value = maHoaDon;

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                items.Add(MapToDto(reader));
            }

            return items;
        }

        public async Task<List<DoanhThuThangDto>> GetDoanhThuTheoThangAsync(string? tuThang, string? denThang)
        {
            string? normTu = NormalizeYearMonth(tuThang, "từ tháng");
            string? normDen = NormalizeYearMonth(denThang, "đến tháng");

            if (normTu is not null && normDen is not null && string.CompareOrdinal(normTu, normDen) > 0)
            {
                throw new BusinessException("Từ tháng không được lớn hơn đến tháng.", 400);
            }

            var conditions = new List<string>();
            if (normTu is not null)
            {
                conditions.Add("thang >= @tuThang");
            }
            if (normDen is not null)
            {
                conditions.Add("thang <= @denThang");
            }

            var whereClause = conditions.Count > 0
                ? "WHERE " + string.Join(" AND ", conditions)
                : string.Empty;

            var sql = $@"
                SELECT
                    thang,
                    tong_so_giao_dich,
                    ISNULL(tong_doanh_thu, 0) AS tong_doanh_thu
                FROM v_doanh_thu_theo_thang
                {whereClause}
                ORDER BY thang DESC;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            if (normTu is not null)
            {
                cmd.Parameters.Add("@tuThang", SqlDbType.NVarChar, 7).Value = normTu;
            }
            if (normDen is not null)
            {
                cmd.Parameters.Add("@denThang", SqlDbType.NVarChar, 7).Value = normDen;
            }

            var items = new List<DoanhThuThangDto>();
            await using var reader = await cmd.ExecuteReaderAsync();
            var ordThang = reader.GetOrdinal("thang");
            var ordSoGd = reader.GetOrdinal("tong_so_giao_dich");
            var ordDoanhThu = reader.GetOrdinal("tong_doanh_thu");

            while (await reader.ReadAsync())
            {
                items.Add(new DoanhThuThangDto
                {
                    Thang = reader.IsDBNull(ordThang) ? string.Empty : reader.GetString(ordThang),
                    TongSoGiaoDich = reader.GetInt32(ordSoGd),
                    TongDoanhThu = reader.GetDecimal(ordDoanhThu)
                });
            }

            return items;
        }

        public async Task<ThanhToanResultDto> CreateAsync(CreateThanhToanRequest req)
        {
            if (!req.SoTienDaTra.HasValue)
            {
                throw new BusinessException("Vui lòng nhập số tiền thanh toán.", 400);
            }

            var soTienDaTra = req.SoTienDaTra.Value;
            if (soTienDaTra <= 0 || soTienDaTra > MaxAmount)
            {
                throw new BusinessException($"Số tiền thanh toán phải lớn hơn 0 và tối đa {MaxAmount:N2}.", 400);
            }
            if (decimal.Round(soTienDaTra, 2) != soTienDaTra)
            {
                throw new BusinessException("Số tiền thanh toán chỉ được có tối đa 2 chữ số thập phân.", 400);
            }

            if (string.IsNullOrWhiteSpace(req.HinhThucThanhToan))
            {
                throw new BusinessException("Vui lòng chọn hình thức thanh toán.", 400);
            }

            var hinhThuc = req.HinhThucThanhToan.Trim().ToUpperInvariant();
            if (!AllowedHinhThuc.Contains(hinhThuc))
            {
                throw new BusinessException(
                    "Hình thức thanh toán không hợp lệ. Chỉ nhận TIEN_MAT, CHUYEN_KHOAN, VNPAY hoặc MOMO.", 400);
            }

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            string maThamChieu = string.Empty;
            try
            {
                int maTheTap;
                decimal thanhTien;
                string trangThaiHoaDonTruoc;

                const string getInvoiceSql = @"
                    SELECT ma_the_tap, thanh_tien, trang_thai_thanh_toan
                    FROM hoa_don WITH (UPDLOCK, HOLDLOCK)
                    WHERE ma_hoa_don = @maHoaDon;";

                await using (var cmd = new SqlCommand(getInvoiceSql, conn, tx))
                {
                    cmd.Parameters.Add("@maHoaDon", SqlDbType.Int).Value = req.MaHoaDon;
                    await using var reader = await cmd.ExecuteReaderAsync();
                    if (!await reader.ReadAsync())
                    {
                        throw new BusinessException($"Không tìm thấy hóa đơn có mã = {req.MaHoaDon}.", 404);
                    }

                    maTheTap = reader.GetInt32(reader.GetOrdinal("ma_the_tap"));
                    thanhTien = reader.GetDecimal(reader.GetOrdinal("thanh_tien"));
                    var ordTrangThai = reader.GetOrdinal("trang_thai_thanh_toan");
                    trangThaiHoaDonTruoc = reader.IsDBNull(ordTrangThai)
                        ? "CHUA_THANH_TOAN"
                        : reader.GetString(ordTrangThai).Trim().ToUpperInvariant();
                }

                if (trangThaiHoaDonTruoc == "DA_HUY")
                {
                    throw new BusinessException("Hóa đơn đã bị hủy, không thể thực hiện thanh toán.", 409);
                }
                if (trangThaiHoaDonTruoc == "DA_THANH_TOAN")
                {
                    throw new BusinessException("Hóa đơn này đã được thanh toán đầy đủ.", 409);
                }

                var tongDaTraTruoc = await GetTotalPaidAsync(conn, tx, req.MaHoaDon);
                var conLaiTruoc = thanhTien - tongDaTraTruoc;

                if (conLaiTruoc <= 0)
                {
                    throw new BusinessException("Hóa đơn không còn dư nợ cần thanh toán.", 409);
                }
                if (soTienDaTra > conLaiTruoc)
                {
                    throw new BusinessException(
                        $"Số tiền thanh toán ({soTienDaTra:N0}) vượt quá số tiền còn lại phải trả ({conLaiTruoc:N0}).", 400);
                }

                // Tự sinh mã tham chiếu duy nhất nếu bỏ trống để tránh lỗi UNIQUE khi có nhiều dòng NULL
                if (!string.IsNullOrWhiteSpace(req.MaThamChieuNganHang))
                {
                    maThamChieu = req.MaThamChieuNganHang.Trim();
                    if (maThamChieu.Length > 100)
                    {
                        throw new BusinessException("Mã tham chiếu ngân hàng tối đa 100 ký tự.", 400);
                    }
                    await EnsureReferenceUniqueAsync(conn, tx, maThamChieu);
                }
                else
                {
                    maThamChieu = await GenerateUniqueReferenceAsync(conn, tx, hinhThuc);
                }

                const string insertSql = @"
                    INSERT INTO thanh_toan (
                        ma_hoa_don,
                        so_tien_da_tra,
                        hinh_thuc_thanh_toan,
                        ma_tham_chieu_ngan_hang,
                        thoi_gian_thanh_toan
                    )
                    VALUES (
                        @maHoaDon,
                        @soTienDaTra,
                        @hinhThucThanhToan,
                        @maThamChieu,
                        COALESCE(@thoiGianThanhToan, GETDATE())
                    );
                    SELECT CAST(SCOPE_IDENTITY() AS INT);";

                int newId;
                await using (var cmd = new SqlCommand(insertSql, conn, tx))
                {
                    cmd.Parameters.Add("@maHoaDon", SqlDbType.Int).Value = req.MaHoaDon;
                    AddDecimalParam(cmd, "@soTienDaTra", soTienDaTra);
                    cmd.Parameters.Add("@hinhThucThanhToan", SqlDbType.VarChar, 20).Value = hinhThuc;
                    cmd.Parameters.Add("@maThamChieu", SqlDbType.VarChar, 100).Value = maThamChieu;
                    cmd.Parameters.Add("@thoiGianThanhToan", SqlDbType.DateTime2).Value =
                        req.ThoiGianThanhToan.HasValue ? req.ThoiGianThanhToan.Value : DBNull.Value;

                    newId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                var tongDaTraSau = tongDaTraTruoc + soTienDaTra;
                var conLaiSau = thanhTien > tongDaTraSau ? thanhTien - tongDaTraSau : 0m;

                // Đọc lại trạng thái hóa đơn sau khi trigger trg_sau_khi_thanh_toan đã chạy
                var trangThaiHoaDonSau = await GetInvoiceStatusAsync(conn, tx, req.MaHoaDon);

                // Fallback an toàn nếu trigger bị tắt trong DB
                if (tongDaTraSau >= thanhTien && trangThaiHoaDonSau != "DA_THANH_TOAN")
                {
                    const string updateInvoiceSql = @"
                        UPDATE hoa_don
                        SET trang_thai_thanh_toan = 'DA_THANH_TOAN'
                        WHERE ma_hoa_don = @maHoaDon;";

                    await using var updCmd = new SqlCommand(updateInvoiceSql, conn, tx);
                    updCmd.Parameters.Add("@maHoaDon", SqlDbType.Int).Value = req.MaHoaDon;
                    await updCmd.ExecuteNonQueryAsync();
                    trangThaiHoaDonSau = "DA_THANH_TOAN";
                }

                var trangThaiTheTap = await GetCardStatusForUpdateAsync(conn, tx, maTheTap);
                var daKichHoatTheTap = false;

                // Thanh toán đủ -> tự động kích hoạt thẻ CHO_KICH_HOAT -> DANG_HOAT_DONG (giữ nguyên ngày bắt đầu/hết hạn)
                if (trangThaiHoaDonSau == "DA_THANH_TOAN" && trangThaiTheTap == "CHO_KICH_HOAT")
                {
                    const string activateCardSql = @"
                        UPDATE the_tap
                        SET trang_thai = 'DANG_HOAT_DONG'
                        WHERE ma_the_tap = @maTheTap
                          AND trang_thai = 'CHO_KICH_HOAT';";

                    await using var actCmd = new SqlCommand(activateCardSql, conn, tx);
                    actCmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = maTheTap;
                    var affected = await actCmd.ExecuteNonQueryAsync();

                    if (affected > 0)
                    {
                        daKichHoatTheTap = true;
                        trangThaiTheTap = "DANG_HOAT_DONG";
                    }
                }

                var giaoDich = await GetByIdInternalAsync(conn, tx, newId);
                await tx.CommitAsync();

                string thongBao;
                if (trangThaiHoaDonSau == "DA_THANH_TOAN")
                {
                    thongBao = daKichHoatTheTap
                        ? "Thanh toán đủ hóa đơn và đã tự động kích hoạt thẻ tập (DANG_HOAT_DONG)."
                        : $"Thanh toán đủ hóa đơn. Thẻ tập hiện ở trạng thái {trangThaiTheTap}.";
                }
                else
                {
                    thongBao = $"Thanh toán một phần thành công. Số tiền còn lại cần thanh toán: {conLaiSau:N0}.";
                }

                return new ThanhToanResultDto
                {
                    GiaoDich = giaoDich,
                    TongDaTraHoaDon = tongDaTraSau,
                    SoTienConLai = conLaiSau,
                    TrangThaiHoaDon = trangThaiHoaDonSau,
                    TrangThaiTheTap = trangThaiTheTap,
                    DaKichHoatTheTap = daKichHoatTheTap,
                    ThongBao = thongBao
                };
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                await tx.RollbackAsync();
                throw new BusinessException($"Mã tham chiếu ngân hàng '{maThamChieu}' đã tồn tại.", 409);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        private static string? NormalizeYearMonth(string? value, string fieldLabel)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var trimmed = value.Trim();
            if (!DateOnly.TryParseExact(
                    trimmed + "-01",
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out _))
            {
                throw new BusinessException($"Giá trị {fieldLabel} không hợp lệ. Vui lòng nhập theo định dạng yyyy-MM (VD: 2026-12).", 400);
            }

            return trimmed;
        }

        private static void AddDecimalParam(SqlCommand cmd, string name, decimal value)
        {
            var param = cmd.Parameters.Add(name, SqlDbType.Decimal);
            param.Precision = 12;
            param.Scale = 2;
            param.Value = value;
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

        private static async Task<string> GetInvoiceStatusAsync(
            SqlConnection conn,
            SqlTransaction tx,
            int maHoaDon)
        {
            const string sql = @"
                SELECT trang_thai_thanh_toan
                FROM hoa_don
                WHERE ma_hoa_don = @maHoaDon;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maHoaDon", SqlDbType.Int).Value = maHoaDon;
            var result = await cmd.ExecuteScalarAsync();

            return result is null || result == DBNull.Value
                ? "CHUA_THANH_TOAN"
                : result.ToString()!.Trim().ToUpperInvariant();
        }

        private static async Task<string> GetCardStatusForUpdateAsync(
            SqlConnection conn,
            SqlTransaction tx,
            int maTheTap)
        {
            const string sql = @"
                SELECT trang_thai
                FROM the_tap WITH (UPDLOCK, HOLDLOCK)
                WHERE ma_the_tap = @maTheTap;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = maTheTap;
            var result = await cmd.ExecuteScalarAsync();

            if (result is null)
            {
                throw new BusinessException($"Không tìm thấy thẻ tập có mã = {maTheTap}.", 404);
            }

            return result == DBNull.Value
                ? string.Empty
                : result.ToString()!.Trim().ToUpperInvariant();
        }

        private static async Task EnsureReferenceUniqueAsync(
            SqlConnection conn,
            SqlTransaction tx,
            string maThamChieu)
        {
            const string sql = @"
                SELECT COUNT(1)
                FROM thanh_toan WITH (UPDLOCK, HOLDLOCK)
                WHERE ma_tham_chieu_ngan_hang = @maThamChieu;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maThamChieu", SqlDbType.VarChar, 100).Value = maThamChieu;

            if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0)
            {
                throw new BusinessException($"Mã tham chiếu ngân hàng '{maThamChieu}' đã tồn tại.", 409);
            }
        }

        private static async Task<string> GenerateUniqueReferenceAsync(
            SqlConnection conn,
            SqlTransaction tx,
            string hinhThuc)
        {
            var prefix = hinhThuc switch
            {
                "TIEN_MAT" => "TM",
                "CHUYEN_KHOAN" => "CK",
                "VNPAY" => "VNP",
                "MOMO" => "MM",
                _ => "TT"
            };

            var timePart = DateTime.Now.ToString("yyyyMMddHHmmss");
            const string checkSql = @"
                SELECT COUNT(1)
                FROM thanh_toan WITH (UPDLOCK, HOLDLOCK)
                WHERE ma_tham_chieu_ngan_hang = @maThamChieu;";

            for (var i = 0; i < 10; i++)
            {
                var suffix = Convert.ToHexString(RandomNumberGenerator.GetBytes(3));
                var candidate = $"{prefix}{timePart}{suffix}";

                await using var cmd = new SqlCommand(checkSql, conn, tx);
                cmd.Parameters.Add("@maThamChieu", SqlDbType.VarChar, 100).Value = candidate;

                if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 0)
                {
                    return candidate;
                }
            }

            throw new BusinessException("Không thể sinh mã tham chiếu tự động, vui lòng thử lại.", 500);
        }

        private static async Task<ThanhToanDto> GetByIdInternalAsync(
            SqlConnection conn,
            SqlTransaction tx,
            int maGiaoDich)
        {
            var sql = $"{BaseSelectSql} WHERE tt.ma_giao_dich = @maGiaoDich;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maGiaoDich", SqlDbType.Int).Value = maGiaoDich;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy giao dịch thanh toán có mã = {maGiaoDich}.", 404);
            }

            return MapToDto(reader);
        }

        private static ThanhToanDto MapToDto(SqlDataReader reader)
        {
            var ordTrangThaiThe = reader.GetOrdinal("trang_thai_the_tap");
            var ordTrangThaiHd = reader.GetOrdinal("trang_thai_hoa_don");
            var ordMaThamChieu = reader.GetOrdinal("ma_tham_chieu_ngan_hang");
            var ordThoiGian = reader.GetOrdinal("thoi_gian_thanh_toan");

            return new ThanhToanDto
            {
                MaGiaoDich = reader.GetInt32(reader.GetOrdinal("ma_giao_dich")),
                MaHoaDon = reader.GetInt32(reader.GetOrdinal("ma_hoa_don")),
                SoHoaDon = reader.GetString(reader.GetOrdinal("so_hoa_don")),
                MaHoiVien = reader.GetInt32(reader.GetOrdinal("ma_hoi_vien")),
                MaTheCode = reader.GetString(reader.GetOrdinal("ma_the_code")),
                TenHoiVien = reader.GetString(reader.GetOrdinal("ten_hoi_vien")),
                MaTheTap = reader.GetInt32(reader.GetOrdinal("ma_the_tap")),
                TrangThaiTheTap = reader.IsDBNull(ordTrangThaiThe) ? string.Empty : reader.GetString(ordTrangThaiThe),
                ThanhTienHoaDon = reader.GetDecimal(reader.GetOrdinal("thanh_tien_hoa_don")),
                TrangThaiHoaDon = reader.IsDBNull(ordTrangThaiHd)
                    ? "CHUA_THANH_TOAN"
                    : reader.GetString(ordTrangThaiHd),
                SoTienDaTra = reader.GetDecimal(reader.GetOrdinal("so_tien_da_tra")),
                HinhThucThanhToan = reader.GetString(reader.GetOrdinal("hinh_thuc_thanh_toan")),
                MaThamChieuNganHang = reader.IsDBNull(ordMaThamChieu) ? null : reader.GetString(ordMaThamChieu),
                ThoiGianThanhToan = reader.IsDBNull(ordThoiGian) ? DateTime.MinValue : reader.GetDateTime(ordThoiGian)
            };
        }
    }
}