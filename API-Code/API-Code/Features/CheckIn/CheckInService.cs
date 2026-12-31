using System.Data;
using API_Code.Features.GoiDichVu;
using Microsoft.Data.SqlClient;

namespace API_Code.Features.CheckIn
{
    public class CheckInService
    {
        private readonly string _connectionString;

        private static readonly HashSet<string> AllowedPhuongThuc = new(StringComparer.OrdinalIgnoreCase)
        {
            "MA_QR",
            "THU_CONG"
        };

        private const string BaseSelectSql = @"
            SELECT
                ci.ma_checkin,
                ci.ma_hoi_vien,
                hv.ma_the_code,
                nd.ho_ten AS ten_hoi_vien,
                ci.gio_vao,
                ci.gio_ra,
                ci.phuong_thuc_quet,
                ci.hop_le,
                ci.ghi_chu
            FROM lich_su_checkin ci
            INNER JOIN hoi_vien hv ON ci.ma_hoi_vien = hv.ma_hoi_vien
            INNER JOIN nguoi_dung nd ON hv.ma_nguoi_dung = nd.ma_nguoi_dung";

        public CheckInService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Không tìm thấy chuỗi kết nối 'DefaultConnection'.");
        }

        public async Task<PagedResult<CheckInDto>> GetAllAsync(CheckInFilterRequest filter)
        {
            var page = filter.Page < 1 ? 1 : filter.Page;
            var pageSize = filter.PageSize < 1 ? 20 : (filter.PageSize > 100 ? 100 : filter.PageSize);
            var offset = (page - 1) * pageSize;

            if (filter.TuNgay.HasValue && filter.DenNgay.HasValue && filter.TuNgay.Value > filter.DenNgay.Value)
            {
                throw new BusinessException("Từ ngày không được lớn hơn đến ngày.", 400);
            }

            string? normalizedPhuongThuc = null;
            if (!string.IsNullOrWhiteSpace(filter.PhuongThucQuet))
            {
                normalizedPhuongThuc = filter.PhuongThucQuet.Trim().ToUpperInvariant();
                if (!AllowedPhuongThuc.Contains(normalizedPhuongThuc))
                {
                    throw new BusinessException(
                        "Phương thức quét không hợp lệ. Chỉ nhận MA_QR hoặc THU_CONG.", 400);
                }
            }

            var conditions = new List<string>();
            if (filter.MaHoiVien.HasValue)
            {
                conditions.Add("ci.ma_hoi_vien = @maHoiVien");
            }
            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                conditions.Add("(hv.ma_the_code LIKE @kw OR nd.ho_ten LIKE @kw)");
            }
            if (normalizedPhuongThuc is not null)
            {
                conditions.Add("ci.phuong_thuc_quet = @phuongThuc");
            }
            if (filter.HopLe.HasValue)
            {
                conditions.Add("ci.hop_le = @hopLe");
            }
            if (filter.DangTrongPhong.HasValue)
            {
                conditions.Add(filter.DangTrongPhong.Value
                    ? "(ci.hop_le = 1 AND ci.gio_ra IS NULL)"
                    : "(ci.hop_le = 0 OR ci.gio_ra IS NOT NULL)");
            }
            if (filter.TuNgay.HasValue)
            {
                conditions.Add("ci.gio_vao >= @tuNgay");
            }
            if (filter.DenNgay.HasValue && filter.DenNgay.Value < DateOnly.MaxValue)
            {
                conditions.Add("ci.gio_vao < @denNgayNext");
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
                if (!string.IsNullOrWhiteSpace(filter.Keyword))
                {
                    cmd.Parameters.Add("@kw", SqlDbType.NVarChar, 120).Value = $"%{filter.Keyword.Trim()}%";
                }
                if (normalizedPhuongThuc is not null)
                {
                    cmd.Parameters.Add("@phuongThuc", SqlDbType.VarChar, 20).Value = normalizedPhuongThuc;
                }
                if (filter.HopLe.HasValue)
                {
                    cmd.Parameters.Add("@hopLe", SqlDbType.Bit).Value = filter.HopLe.Value;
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
                FROM lich_su_checkin ci
                INNER JOIN hoi_vien hv ON ci.ma_hoi_vien = hv.ma_hoi_vien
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
                ORDER BY ci.gio_vao DESC, ci.ma_checkin DESC
                OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";

            var items = new List<CheckInDto>();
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

            return new PagedResult<CheckInDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<CheckInDto> GetByIdAsync(int maCheckin)
        {
            var sql = $"{BaseSelectSql} WHERE ci.ma_checkin = @maCheckin;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maCheckin", SqlDbType.Int).Value = maCheckin;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy lượt check-in có mã = {maCheckin}.", 404);
            }

            return MapToDto(reader);
        }

        public async Task<CheckInDto> CheckInByQrAsync(CheckInQrRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.MaQrToken))
            {
                throw new BusinessException("Vui lòng truyền mã QR token.", 400);
            }

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                var member = await FindMemberByQrAsync(conn, tx, req.MaQrToken.Trim());
                if (member is null)
                {
                    throw new BusinessException("Không tìm thấy hội viên khớp với mã QR này.", 404);
                }

                var newId = await PerformCheckInAsync(conn, tx, member, "MA_QR", req.GhiChu);
                await tx.CommitAsync();
                return await GetByIdAsync(newId);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<CheckInDto> CheckInThuCongAsync(CheckInThuCongRequest req)
        {
            var hasMaHoiVien = req.MaHoiVien.HasValue;
            var hasMaTheCode = !string.IsNullOrWhiteSpace(req.MaTheCode);

            if (!hasMaHoiVien && !hasMaTheCode)
            {
                throw new BusinessException("Vui lòng cung cấp mã hội viên (maHoiVien) hoặc mã thẻ (maTheCode).", 400);
            }

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                var member = await FindMemberManualAsync(
                    conn,
                    tx,
                    req.MaHoiVien,
                    hasMaTheCode ? req.MaTheCode!.Trim().ToUpperInvariant() : null);

                if (member is null)
                {
                    throw new BusinessException("Không tìm thấy hội viên khớp với thông tin đã nhập.", 404);
                }

                var newId = await PerformCheckInAsync(conn, tx, member, "THU_CONG", req.GhiChu);
                await tx.CommitAsync();
                return await GetByIdAsync(newId);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<CheckInDto> CheckOutAsync(int maCheckin, CheckOutRequest req)
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                bool hopLe;
                DateTime? gioRa;
                string? oldGhiChu;

                const string selectSql = @"
                    SELECT hop_le, gio_ra, ghi_chu
                    FROM lich_su_checkin WITH (UPDLOCK, HOLDLOCK)
                    WHERE ma_checkin = @maCheckin;";

                await using (var cmd = new SqlCommand(selectSql, conn, tx))
                {
                    cmd.Parameters.Add("@maCheckin", SqlDbType.Int).Value = maCheckin;
                    await using var reader = await cmd.ExecuteReaderAsync();
                    if (!await reader.ReadAsync())
                    {
                        throw new BusinessException($"Không tìm thấy lượt check-in có mã = {maCheckin}.", 404);
                    }

                    hopLe = reader.GetBoolean(reader.GetOrdinal("hop_le"));
                    var ordGioRa = reader.GetOrdinal("gio_ra");
                    gioRa = reader.IsDBNull(ordGioRa) ? null : reader.GetDateTime(ordGioRa);
                    var ordGhiChu = reader.GetOrdinal("ghi_chu");
                    oldGhiChu = reader.IsDBNull(ordGhiChu) ? null : reader.GetString(ordGhiChu);
                }

                if (!hopLe)
                {
                    throw new BusinessException("Lượt check-in này không hợp lệ nên không thể check-out.", 409);
                }

                if (gioRa.HasValue)
                {
                    throw new BusinessException("Lượt check-in này đã được check-out trước đó.", 409);
                }

                var updatedGhiChu = MergeNote(oldGhiChu, req.GhiChu, "Check-out");

                const string updateSql = @"
                    UPDATE lich_su_checkin
                    SET gio_ra = CASE WHEN GETDATE() < gio_vao THEN gio_vao ELSE GETDATE() END,
                        ghi_chu = @ghiChu
                    WHERE ma_checkin = @maCheckin;";

                await using (var cmd = new SqlCommand(updateSql, conn, tx))
                {
                    cmd.Parameters.Add("@maCheckin", SqlDbType.Int).Value = maCheckin;
                    cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, 255).Value =
                        updatedGhiChu is null ? DBNull.Value : updatedGhiChu;
                    await cmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return await GetByIdAsync(maCheckin);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        private static async Task<int> PerformCheckInAsync(
            SqlConnection conn,
            SqlTransaction tx,
            MemberInfo member,
            string phuongThuc,
            string? extraGhiChu)
        {
            bool hopLe;
            string systemNote;

            if (!member.TrangThaiHoatDong)
            {
                hopLe = false;
                systemNote = "Từ chối: Tài khoản hội viên đang bị khóa";
            }
            else
            {
                var (isValidCard, cardMessage) = await EvaluateCardAsync(conn, tx, member.MaHoiVien);
                hopLe = isValidCard;
                systemNote = cardMessage;
            }

            if (hopLe)
            {
                var openCheckinId = await FindOpenCheckInIdAsync(conn, tx, member.MaHoiVien);
                if (openCheckinId.HasValue)
                {
                    throw new BusinessException(
                        $"Hội viên hiện đang ở trong phòng tập (mã check-in = {openCheckinId.Value}). Vui lòng check-out trước.",
                        409);
                }
            }

            var finalGhiChu = MergeNote(systemNote, extraGhiChu, null);

            const string insertSql = @"
                INSERT INTO lich_su_checkin (ma_hoi_vien, gio_vao, gio_ra, phuong_thuc_quet, hop_le, ghi_chu)
                VALUES (@maHoiVien, GETDATE(), NULL, @phuongThuc, @hopLe, @ghiChu);
                SELECT CAST(SCOPE_IDENTITY() AS INT);";

            await using var cmd = new SqlCommand(insertSql, conn, tx);
            cmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = member.MaHoiVien;
            cmd.Parameters.Add("@phuongThuc", SqlDbType.VarChar, 20).Value = phuongThuc;
            cmd.Parameters.Add("@hopLe", SqlDbType.Bit).Value = hopLe;
            cmd.Parameters.Add("@ghiChu", SqlDbType.NVarChar, 255).Value =
                finalGhiChu is null ? DBNull.Value : finalGhiChu;

            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        private static async Task<(bool HopLe, string Message)> EvaluateCardAsync(
            SqlConnection conn,
            SqlTransaction tx,
            int maHoiVien)
        {
            const string sql = @"
                SELECT ngay_bat_dau, ngay_het_han, trang_thai
                FROM the_tap WITH (UPDLOCK, HOLDLOCK)
                WHERE ma_hoi_vien = @maHoiVien
                ORDER BY ngay_het_han DESC, ma_the_tap DESC;";

            var cards = new List<CardInfo>();
            await using (var cmd = new SqlCommand(sql, conn, tx))
            {
                cmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = maHoiVien;
                await using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var ordTrangThai = reader.GetOrdinal("trang_thai");
                    var trangThai = reader.IsDBNull(ordTrangThai)
                        ? string.Empty
                        : reader.GetString(ordTrangThai).Trim().ToUpperInvariant();

                    cards.Add(new CardInfo(
                        DateOnly.FromDateTime(reader.GetDateTime(reader.GetOrdinal("ngay_bat_dau"))),
                        DateOnly.FromDateTime(reader.GetDateTime(reader.GetOrdinal("ngay_het_han"))),
                        trangThai));
                }
            }

            if (cards.Count == 0)
            {
                return (false, "Từ chối: Hội viên chưa có thẻ tập nào");
            }

            var today = DateOnly.FromDateTime(DateTime.Today);

            // Ưu tiên thẻ đang hoạt động còn hạn có ngày hết hạn xa nhất
            var activeCard = cards.FirstOrDefault(c =>
                c.TrangThai == "DANG_HOAT_DONG" && c.NgayBatDau <= today && c.NgayHetHan >= today);

            if (activeCard is not null)
            {
                var daysLeft = activeCard.NgayHetHan.DayNumber - today.DayNumber;
                if (daysLeft == 0)
                {
                    return (true, "Hợp lệ - Cảnh báo thẻ hết hạn hôm nay");
                }
                if (daysLeft <= 7)
                {
                    return (true, $"Hợp lệ - Cảnh báo còn {daysLeft} ngày hết hạn");
                }
                return (true, $"Hợp lệ - Còn {daysLeft} ngày");
            }

            var futureCard = cards.FirstOrDefault(c => c.TrangThai == "DANG_HOAT_DONG" && c.NgayBatDau > today);
            if (futureCard is not null)
            {
                return (false, $"Từ chối: Thẻ tập chưa đến ngày bắt đầu ({futureCard.NgayBatDau:dd/MM/yyyy})");
            }

            if (cards.Any(c => c.TrangThai == "BAO_LUU"))
            {
                return (false, "Từ chối: Thẻ tập đang ở trạng thái bảo lưu");
            }

            if (cards.Any(c => c.TrangThai == "CHO_KICH_HOAT"))
            {
                return (false, "Từ chối: Thẻ tập chưa được kích hoạt");
            }

            var latestCard = cards[0];
            if (latestCard.NgayHetHan < today)
            {
                return (false, $"Từ chối: Thẻ tập đã hết hạn từ ngày {latestCard.NgayHetHan:dd/MM/yyyy}");
            }

            return (false, "Từ chối: Thẻ tập hiện không còn hiệu lực");
        }

        private static async Task<int?> FindOpenCheckInIdAsync(SqlConnection conn, SqlTransaction tx, int maHoiVien)
        {
            const string sql = @"
                SELECT TOP 1 ma_checkin
                FROM lich_su_checkin WITH (UPDLOCK, HOLDLOCK)
                WHERE ma_hoi_vien = @maHoiVien
                  AND hop_le = 1
                  AND gio_ra IS NULL
                ORDER BY gio_vao DESC, ma_checkin DESC;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = maHoiVien;
            var result = await cmd.ExecuteScalarAsync();
            return result is null || result == DBNull.Value ? null : Convert.ToInt32(result);
        }

        private static async Task<MemberInfo?> FindMemberByQrAsync(
            SqlConnection conn,
            SqlTransaction tx,
            string maQrToken)
        {
            const string sql = @"
                SELECT hv.ma_hoi_vien, nd.trang_thai_hoat_dong
                FROM hoi_vien hv
                INNER JOIN nguoi_dung nd ON hv.ma_nguoi_dung = nd.ma_nguoi_dung
                WHERE hv.ma_qr_token = @maQrToken;";

            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@maQrToken", SqlDbType.VarChar, 255).Value = maQrToken;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                return null;
            }

            return new MemberInfo(
                reader.GetInt32(reader.GetOrdinal("ma_hoi_vien")),
                reader.GetBoolean(reader.GetOrdinal("trang_thai_hoat_dong")));
        }

        private static async Task<MemberInfo?> FindMemberManualAsync(
            SqlConnection conn,
            SqlTransaction tx,
            int? maHoiVien,
            string? maTheCode)
        {
            var conditions = new List<string>();
            if (maHoiVien.HasValue)
            {
                conditions.Add("hv.ma_hoi_vien = @maHoiVien");
            }
            if (maTheCode is not null)
            {
                conditions.Add("hv.ma_the_code = @maTheCode");
            }

            var sql = $@"
                SELECT hv.ma_hoi_vien, nd.trang_thai_hoat_dong
                FROM hoi_vien hv
                INNER JOIN nguoi_dung nd ON hv.ma_nguoi_dung = nd.ma_nguoi_dung
                WHERE {string.Join(" AND ", conditions)};";

            await using var cmd = new SqlCommand(sql, conn, tx);
            if (maHoiVien.HasValue)
            {
                cmd.Parameters.Add("@maHoiVien", SqlDbType.Int).Value = maHoiVien.Value;
            }
            if (maTheCode is not null)
            {
                cmd.Parameters.Add("@maTheCode", SqlDbType.VarChar, 20).Value = maTheCode;
            }

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                return null;
            }

            return new MemberInfo(
                reader.GetInt32(reader.GetOrdinal("ma_hoi_vien")),
                reader.GetBoolean(reader.GetOrdinal("trang_thai_hoat_dong")));
        }

        private static string? MergeNote(string? baseNote, string? extraNote, string? prefix)
        {
            var hasBase = !string.IsNullOrWhiteSpace(baseNote);
            var hasExtra = !string.IsNullOrWhiteSpace(extraNote);

            if (!hasBase && !hasExtra)
            {
                return null;
            }

            string merged;
            if (!hasExtra)
            {
                merged = baseNote!.Trim();
            }
            else
            {
                var formattedExtra = string.IsNullOrWhiteSpace(prefix)
                    ? extraNote!.Trim()
                    : $"{prefix}: {extraNote!.Trim()}";

                merged = hasBase
                    ? $"{baseNote!.Trim()} | {formattedExtra}"
                    : formattedExtra;
            }

            return merged.Length <= 255 ? merged : merged[..255];
        }

        private static CheckInDto MapToDto(SqlDataReader reader)
        {
            var ordTenHoiVien = reader.GetOrdinal("ten_hoi_vien");
            var ordGioRa = reader.GetOrdinal("gio_ra");
            var ordPhuongThuc = reader.GetOrdinal("phuong_thuc_quet");
            var ordGhiChu = reader.GetOrdinal("ghi_chu");

            return new CheckInDto
            {
                MaCheckin = reader.GetInt32(reader.GetOrdinal("ma_checkin")),
                MaHoiVien = reader.GetInt32(reader.GetOrdinal("ma_hoi_vien")),
                MaTheCode = reader.GetString(reader.GetOrdinal("ma_the_code")),
                TenHoiVien = reader.IsDBNull(ordTenHoiVien) ? string.Empty : reader.GetString(ordTenHoiVien),
                GioVao = reader.GetDateTime(reader.GetOrdinal("gio_vao")),
                GioRa = reader.IsDBNull(ordGioRa) ? null : reader.GetDateTime(ordGioRa),
                PhuongThucQuet = reader.IsDBNull(ordPhuongThuc) ? "MA_QR" : reader.GetString(ordPhuongThuc),
                HopLe = reader.GetBoolean(reader.GetOrdinal("hop_le")),
                GhiChu = reader.IsDBNull(ordGhiChu) ? null : reader.GetString(ordGhiChu)
            };
        }

        private sealed record MemberInfo(int MaHoiVien, bool TrangThaiHoatDong);

        private sealed record CardInfo(DateOnly NgayBatDau, DateOnly NgayHetHan, string TrangThai);
    }
}