using Microsoft.Data.SqlClient;
using System.Data;
using System.Text.Encodings.Web;
using System.Text.Json;


namespace API_Code.Features.GoiDichVu
    {
        public class BusinessException : Exception
        {
            public int StatusCode { get; }

            public BusinessException(string message, int statusCode = 400) : base(message)
            {
                StatusCode = statusCode;
            }
        }

        public class GoiDichVuService
        {
            private readonly string _connectionString;

            private static readonly JsonSerializerOptions AuditJsonOptions = new()
            {
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };

            public GoiDichVuService(IConfiguration configuration)
            {
                _connectionString = configuration.GetConnectionString("DefaultConnection")
                    ?? throw new InvalidOperationException("Chưa cấu hình DefaultConnection trong appsettings.");
            }

            public async Task<List<GoiDichVuDto>> GetAllAsync(
                string vaiTro, bool? chiDangApDung, string? loaiGoi, string? keyword)
            {
                var result = new List<GoiDichVuDto>();

                await using var conn = new SqlConnection(_connectionString);
                await conn.OpenAsync();

                var sql = @"
                SELECT ma_goi, ten_goi, loai_goi, thoi_han_ngay, so_buoi_pt, don_gia, mo_ta, dang_ap_dung
                FROM goi_dich_vu
                WHERE 1 = 1";

                await using var cmd = new SqlCommand { Connection = conn };

                if (vaiTro != "ADMIN")
                {
                    sql += " AND dang_ap_dung = 1";
                }
                else if (chiDangApDung.HasValue)
                {
                    sql += " AND dang_ap_dung = @dangApDung";
                    cmd.Parameters.Add("@dangApDung", SqlDbType.Bit).Value = chiDangApDung.Value;
                }

                if (!string.IsNullOrWhiteSpace(loaiGoi))
                {
                    sql += " AND loai_goi = @loaiGoi";
                    cmd.Parameters.Add("@loaiGoi", SqlDbType.VarChar, 20).Value = loaiGoi.Trim();
                }

                if (!string.IsNullOrWhiteSpace(keyword))
                {
                    sql += " AND (ten_goi LIKE @keyword OR mo_ta LIKE @keyword)";
                    cmd.Parameters.Add("@keyword", SqlDbType.NVarChar, 200).Value = $"%{keyword.Trim()}%";
                }

                sql += " ORDER BY dang_ap_dung DESC, don_gia ASC;";
                cmd.CommandText = sql;

                await using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    result.Add(MapGoiDichVu(reader));
                }

                return result;
            }

            public async Task<GoiDichVuDto> GetByIdAsync(int maGoi, string vaiTro)
            {
                await using var conn = new SqlConnection(_connectionString);
                await conn.OpenAsync();

                var sql = @"
                SELECT ma_goi, ten_goi, loai_goi, thoi_han_ngay, so_buoi_pt, don_gia, mo_ta, dang_ap_dung
                FROM goi_dich_vu
                WHERE ma_goi = @maGoi";

                if (vaiTro != "ADMIN")
                    sql += " AND dang_ap_dung = 1";

                await using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@maGoi", SqlDbType.Int).Value = maGoi;

                await using var reader = await cmd.ExecuteReaderAsync();
                if (!await reader.ReadAsync())
                    throw new BusinessException("Không tìm thấy gói dịch vụ.", 404);

                return MapGoiDichVu(reader);
            }

            public async Task<GoiDichVuDto> CreateAsync(CreateGoiDichVuRequest req, int maNguoiThucHien)
            {
                var tenGoi = req.TenGoi.Trim();
                var loaiGoi = req.LoaiGoi.Trim();
                var moTa = string.IsNullOrWhiteSpace(req.MoTa) ? null : req.MoTa.Trim();
                var lyDo = string.IsNullOrWhiteSpace(req.LyDo) ? "Tạo gói dịch vụ mới" : req.LyDo.Trim();

                ValidateLoaiVaSoBuoi(loaiGoi, req.SoBuoiPt);

                await using var conn = new SqlConnection(_connectionString);
                await conn.OpenAsync();
                await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

                try
                {
                    if (await ExistsActiveByNameAsync(conn, tx, tenGoi, excludeMaGoi: null))
                        throw new BusinessException("Đã tồn tại gói dịch vụ đang áp dụng với tên này.", 409);

                    const string insertSql = @"
                    INSERT INTO goi_dich_vu (ten_goi, loai_goi, thoi_han_ngay, so_buoi_pt, don_gia, mo_ta, dang_ap_dung)
                    OUTPUT INSERTED.ma_goi
                    VALUES (@tenGoi, @loaiGoi, @thoiHanNgay, @soBuoiPt, @donGia, @moTa, 1);";

                    int maGoiMoi;
                    await using (var cmd = new SqlCommand(insertSql, conn, tx))
                    {
                        cmd.Parameters.Add("@tenGoi", SqlDbType.NVarChar, 100).Value = tenGoi;
                        cmd.Parameters.Add("@loaiGoi", SqlDbType.VarChar, 20).Value = loaiGoi;
                        cmd.Parameters.Add("@thoiHanNgay", SqlDbType.Int).Value = req.ThoiHanNgay;
                        cmd.Parameters.Add("@soBuoiPt", SqlDbType.Int).Value = req.SoBuoiPt;
                        AddDecimalParam(cmd, "@donGia", req.DonGia);
                        cmd.Parameters.Add("@moTa", SqlDbType.NVarChar, -1).Value = (object?)moTa ?? DBNull.Value;

                        maGoiMoi = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                    }

                    var dto = new GoiDichVuDto
                    {
                        MaGoi = maGoiMoi,
                        TenGoi = tenGoi,
                        LoaiGoi = loaiGoi,
                        ThoiHanNgay = req.ThoiHanNgay,
                        SoBuoiPt = req.SoBuoiPt,
                        DonGia = req.DonGia,
                        MoTa = moTa,
                        DangApDung = true
                    };

                    await InsertAuditLogAsync(conn, tx, maGoiMoi, maNguoiThucHien, "TAO_GOI", null, SerializeSnapshot(dto), lyDo);
                    await tx.CommitAsync();

                    return dto;
                }
                catch (SqlException ex) when (ex.Number == 547)
                {
                    throw new BusinessException("Mã người thực hiện không tồn tại hoặc dữ liệu vi phạm ràng buộc DB.", 400);
                }
            }

            public async Task<GoiDichVuDto> UpdateAsync(int maGoi, UpdateGoiDichVuRequest req, int maNguoiThucHien)
            {
                var tenGoi = req.TenGoi.Trim();
                var loaiGoi = req.LoaiGoi.Trim();
                var moTa = string.IsNullOrWhiteSpace(req.MoTa) ? null : req.MoTa.Trim();
                var lyDo = req.LyDo.Trim();

                ValidateLoaiVaSoBuoi(loaiGoi, req.SoBuoiPt);

                await using var conn = new SqlConnection(_connectionString);
                await conn.OpenAsync();
                await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

                try
                {
                    var existing = await ReadGoiByIdAsync(conn, tx, maGoi)
                        ?? throw new BusinessException("Không tìm thấy gói dịch vụ.", 404);

                    var hasChanged =
                        existing.TenGoi != tenGoi ||
                        existing.LoaiGoi != loaiGoi ||
                        existing.ThoiHanNgay != req.ThoiHanNgay ||
                        existing.SoBuoiPt != req.SoBuoiPt ||
                        existing.DonGia != req.DonGia ||
                        existing.MoTa != moTa;

                    if (!hasChanged)
                        return existing;

                    if (existing.DangApDung && existing.TenGoi != tenGoi &&
                        await ExistsActiveByNameAsync(conn, tx, tenGoi, excludeMaGoi: maGoi))
                    {
                        throw new BusinessException("Đã tồn tại gói dịch vụ đang áp dụng với tên này.", 409);
                    }

                    var giaTriCu = SerializeSnapshot(existing);

                    const string updateSql = @"
                    UPDATE goi_dich_vu
                    SET ten_goi = @tenGoi,
                        loai_goi = @loaiGoi,
                        thoi_han_ngay = @thoiHanNgay,
                        so_buoi_pt = @soBuoiPt,
                        don_gia = @donGia,
                        mo_ta = @moTa
                    WHERE ma_goi = @maGoi;";

                    await using (var cmd = new SqlCommand(updateSql, conn, tx))
                    {
                        cmd.Parameters.Add("@tenGoi", SqlDbType.NVarChar, 100).Value = tenGoi;
                        cmd.Parameters.Add("@loaiGoi", SqlDbType.VarChar, 20).Value = loaiGoi;
                        cmd.Parameters.Add("@thoiHanNgay", SqlDbType.Int).Value = req.ThoiHanNgay;
                        cmd.Parameters.Add("@soBuoiPt", SqlDbType.Int).Value = req.SoBuoiPt;
                        AddDecimalParam(cmd, "@donGia", req.DonGia);
                        cmd.Parameters.Add("@moTa", SqlDbType.NVarChar, -1).Value = (object?)moTa ?? DBNull.Value;
                        cmd.Parameters.Add("@maGoi", SqlDbType.Int).Value = maGoi;

                        await cmd.ExecuteNonQueryAsync();
                    }

                    var updated = new GoiDichVuDto
                    {
                        MaGoi = maGoi,
                        TenGoi = tenGoi,
                        LoaiGoi = loaiGoi,
                        ThoiHanNgay = req.ThoiHanNgay,
                        SoBuoiPt = req.SoBuoiPt,
                        DonGia = req.DonGia,
                        MoTa = moTa,
                        DangApDung = existing.DangApDung
                    };

                    await InsertAuditLogAsync(conn, tx, maGoi, maNguoiThucHien, "SUA_GOI", giaTriCu, SerializeSnapshot(updated), lyDo);
                    await tx.CommitAsync();

                    return updated;
                }
                catch (SqlException ex) when (ex.Number == 547)
                {
                    throw new BusinessException("Mã người thực hiện không tồn tại hoặc dữ liệu vi phạm ràng buộc DB.", 400);
                }
            }

            public async Task<GoiDichVuDto> SetTrangThaiAsync(int maGoi, bool dangApDung, string lyDo, int maNguoiThucHien)
            {
                await using var conn = new SqlConnection(_connectionString);
                await conn.OpenAsync();
                await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

                try
                {
                    var existing = await ReadGoiByIdAsync(conn, tx, maGoi)
                        ?? throw new BusinessException("Không tìm thấy gói dịch vụ.", 404);

                    if (existing.DangApDung == dangApDung)
                    {
                        var text = dangApDung ? "đang áp dụng" : "đã ngừng áp dụng";
                        throw new BusinessException($"Gói dịch vụ hiện đã ở trạng thái {text}.", 409);
                    }

                    if (dangApDung && await ExistsActiveByNameAsync(conn, tx, existing.TenGoi, excludeMaGoi: maGoi))
                        throw new BusinessException("Không thể kích hoạt lại vì đã có gói đang áp dụng trùng tên.", 409);

                    var giaTriCu = JsonSerializer.Serialize(new { dang_ap_dung = existing.DangApDung }, AuditJsonOptions);
                    var giaTriMoi = JsonSerializer.Serialize(new { dang_ap_dung = dangApDung }, AuditJsonOptions);
                    var loaiThaoTac = dangApDung ? "KICH_HOAT_GOI" : "NGUNG_GOI";
                    var reason = string.IsNullOrWhiteSpace(lyDo)
                        ? (dangApDung ? "Kích hoạt lại gói dịch vụ" : "Ngừng áp dụng gói dịch vụ")
                        : lyDo.Trim();

                    const string updateSql = @"
                    UPDATE goi_dich_vu
                    SET dang_ap_dung = @dangApDung
                    WHERE ma_goi = @maGoi;";

                    await using (var cmd = new SqlCommand(updateSql, conn, tx))
                    {
                        cmd.Parameters.Add("@dangApDung", SqlDbType.Bit).Value = dangApDung;
                        cmd.Parameters.Add("@maGoi", SqlDbType.Int).Value = maGoi;
                        await cmd.ExecuteNonQueryAsync();
                    }

                    await InsertAuditLogAsync(conn, tx, maGoi, maNguoiThucHien, loaiThaoTac, giaTriCu, giaTriMoi, reason);
                    await tx.CommitAsync();

                    existing.DangApDung = dangApDung;
                    return existing;
                }
                catch (SqlException ex) when (ex.Number == 547)
                {
                    throw new BusinessException("Mã người thực hiện không tồn tại hoặc dữ liệu vi phạm ràng buộc DB.", 400);
                }
            }

            public async Task<PagedResult<AuditLogResponseDto>> GetAuditLogsAsync(AuditLogFilterRequest filter)
            {
                var page = Math.Max(1, filter.Page);
                var pageSize = Math.Clamp(filter.PageSize, 1, 100);
                var offset = (page - 1) * pageSize;

                var whereSql = " WHERE 1 = 1";
                if (filter.MaTheTap.HasValue)
                    whereSql += " AND l.ma_the_tap = @maTheTap";
                if (filter.MaGoi.HasValue)
                    whereSql += " AND (l.ma_goi = @maGoi OR tt.ma_goi = @maGoi)";
                if (!string.IsNullOrWhiteSpace(filter.LoaiThaoTac))
                    whereSql += " AND l.loai_thao_tac = @loaiThaoTac";
                if (filter.TuNgay.HasValue)
                    whereSql += " AND l.thoi_gian_thay_doi >= @tuNgay";
                if (filter.DenNgay.HasValue)
                    whereSql += " AND l.thoi_gian_thay_doi < @denNgaySau";

                const string fromSql = @"
                FROM lich_su_thay_doi_goi l
                INNER JOIN nguoi_dung nd ON l.ma_nguoi_thuc_hien = nd.ma_nguoi_dung
                LEFT JOIN the_tap tt ON l.ma_the_tap = tt.ma_the_tap
                LEFT JOIN hoi_vien hv ON tt.ma_hoi_vien = hv.ma_hoi_vien
                LEFT JOIN goi_dich_vu g_direct ON l.ma_goi = g_direct.ma_goi
                LEFT JOIN goi_dich_vu g_card ON tt.ma_goi = g_card.ma_goi";

                await using var conn = new SqlConnection(_connectionString);
                await conn.OpenAsync();

                int totalCount;
                await using (var countCmd = new SqlCommand($"SELECT COUNT(1) {fromSql} {whereSql};", conn))
                {
                    AddAuditFilterParams(countCmd, filter);
                    totalCount = Convert.ToInt32(await countCmd.ExecuteScalarAsync());
                }

                var dataSql = $@"
                SELECT
                    l.ma_lich_su,
                    l.ma_the_tap,
                    hv.ma_the_code,
                    COALESCE(l.ma_goi, tt.ma_goi) AS ma_goi,
                    COALESCE(g_direct.ten_goi, g_card.ten_goi) AS ten_goi,
                    l.ma_nguoi_thuc_hien,
                    nd.ho_ten AS ten_nguoi_thuc_hien,
                    l.loai_thao_tac,
                    l.gia_tri_cu,
                    l.gia_tri_moi,
                    l.ly_do,
                    l.thoi_gian_thay_doi
                {fromSql}
                {whereSql}
                ORDER BY l.thoi_gian_thay_doi DESC, l.ma_lich_su DESC
                OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";

                var items = new List<AuditLogResponseDto>();
                await using (var dataCmd = new SqlCommand(dataSql, conn))
                {
                    AddAuditFilterParams(dataCmd, filter);
                    dataCmd.Parameters.Add("@offset", SqlDbType.Int).Value = offset;
                    dataCmd.Parameters.Add("@pageSize", SqlDbType.Int).Value = pageSize;

                    await using var reader = await dataCmd.ExecuteReaderAsync();
                    while (await reader.ReadAsync())
                    {
                        items.Add(MapAuditLog(reader));
                    }
                }

                return new PagedResult<AuditLogResponseDto>
                {
                    Items = items,
                    TotalCount = totalCount,
                    Page = page,
                    PageSize = pageSize,
                    TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
                };
            }

            private static async Task<GoiDichVuDto?> ReadGoiByIdAsync(
                SqlConnection conn, SqlTransaction tx, int maGoi)
            {
                const string sql = @"
                SELECT ma_goi, ten_goi, loai_goi, thoi_han_ngay, so_buoi_pt, don_gia, mo_ta, dang_ap_dung
                FROM goi_dich_vu
                WHERE ma_goi = @maGoi;";

                await using var cmd = new SqlCommand(sql, conn, tx);
                cmd.Parameters.Add("@maGoi", SqlDbType.Int).Value = maGoi;

                await using var reader = await cmd.ExecuteReaderAsync();
                return await reader.ReadAsync() ? MapGoiDichVu(reader) : null;
            }

            private static async Task<bool> ExistsActiveByNameAsync(
                SqlConnection conn, SqlTransaction tx, string tenGoi, int? excludeMaGoi)
            {
                var sql = "SELECT COUNT(1) FROM goi_dich_vu WHERE dang_ap_dung = 1 AND ten_goi = @tenGoi";
                if (excludeMaGoi.HasValue)
                    sql += " AND ma_goi <> @excludeMaGoi";

                await using var cmd = new SqlCommand(sql, conn, tx);
                cmd.Parameters.Add("@tenGoi", SqlDbType.NVarChar, 100).Value = tenGoi;
                if (excludeMaGoi.HasValue)
                    cmd.Parameters.Add("@excludeMaGoi", SqlDbType.Int).Value = excludeMaGoi.Value;

                return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
            }

            private static async Task InsertAuditLogAsync(
                SqlConnection conn,
                SqlTransaction tx,
                int maGoi,
                int maNguoiThucHien,
                string loaiThaoTac,
                string? giaTriCu,
                string? giaTriMoi,
                string lyDo)
            {
                const string sql = @"
                INSERT INTO lich_su_thay_doi_goi
                    (ma_the_tap, ma_goi, ma_nguoi_thuc_hien, loai_thao_tac, gia_tri_cu, gia_tri_moi, ly_do)
                VALUES
                    (NULL, @maGoi, @maNguoiThucHien, @loaiThaoTac, @giaTriCu, @giaTriMoi, @lyDo);";

                await using var cmd = new SqlCommand(sql, conn, tx);
                cmd.Parameters.Add("@maGoi", SqlDbType.Int).Value = maGoi;
                cmd.Parameters.Add("@maNguoiThucHien", SqlDbType.Int).Value = maNguoiThucHien;
                cmd.Parameters.Add("@loaiThaoTac", SqlDbType.VarChar, 20).Value = loaiThaoTac;
                cmd.Parameters.Add("@giaTriCu", SqlDbType.NVarChar, -1).Value = (object?)giaTriCu ?? DBNull.Value;
                cmd.Parameters.Add("@giaTriMoi", SqlDbType.NVarChar, -1).Value = (object?)giaTriMoi ?? DBNull.Value;
                cmd.Parameters.Add("@lyDo", SqlDbType.NVarChar, 255).Value = lyDo;

                await cmd.ExecuteNonQueryAsync();
            }

            private static void AddAuditFilterParams(SqlCommand cmd, AuditLogFilterRequest filter)
            {
                if (filter.MaTheTap.HasValue)
                    cmd.Parameters.Add("@maTheTap", SqlDbType.Int).Value = filter.MaTheTap.Value;
                if (filter.MaGoi.HasValue)
                    cmd.Parameters.Add("@maGoi", SqlDbType.Int).Value = filter.MaGoi.Value;
                if (!string.IsNullOrWhiteSpace(filter.LoaiThaoTac))
                    cmd.Parameters.Add("@loaiThaoTac", SqlDbType.VarChar, 20).Value = filter.LoaiThaoTac.Trim();
                if (filter.TuNgay.HasValue)
                    cmd.Parameters.Add("@tuNgay", SqlDbType.DateTime2).Value = filter.TuNgay.Value.Date;
                if (filter.DenNgay.HasValue)
                    cmd.Parameters.Add("@denNgaySau", SqlDbType.DateTime2).Value = filter.DenNgay.Value.Date.AddDays(1);
            }

            private static void AddDecimalParam(SqlCommand cmd, string name, decimal value)
            {
                var p = cmd.Parameters.Add(name, SqlDbType.Decimal);
                p.Precision = 12;
                p.Scale = 2;
                p.Value = value;
            }

            private static void ValidateLoaiVaSoBuoi(string loaiGoi, int soBuoiPt)
            {
                if (loaiGoi == "COMBO_PT" && soBuoiPt <= 0)
                    throw new BusinessException("Gói COMBO_PT phải có số buổi PT lớn hơn 0.");

                if (loaiGoi != "COMBO_PT" && soBuoiPt > 0)
                    throw new BusinessException("Chỉ gói COMBO_PT mới được thiết lập số buổi PT kèm theo.");
            }

            private static string SerializeSnapshot(GoiDichVuDto g) => JsonSerializer.Serialize(new
            {
                ten_goi = g.TenGoi,
                loai_goi = g.LoaiGoi,
                thoi_han_ngay = g.ThoiHanNgay,
                so_buoi_pt = g.SoBuoiPt,
                don_gia = g.DonGia,
                mo_ta = g.MoTa,
                dang_ap_dung = g.DangApDung
            }, AuditJsonOptions);

            private static GoiDichVuDto MapGoiDichVu(SqlDataReader r) => new()
            {
                MaGoi = r.GetInt32(r.GetOrdinal("ma_goi")),
                TenGoi = r.GetString(r.GetOrdinal("ten_goi")),
                LoaiGoi = r.GetString(r.GetOrdinal("loai_goi")),
                ThoiHanNgay = r.GetInt32(r.GetOrdinal("thoi_han_ngay")),
                SoBuoiPt = r.GetInt32(r.GetOrdinal("so_buoi_pt")),
                DonGia = r.GetDecimal(r.GetOrdinal("don_gia")),
                MoTa = r.IsDBNull(r.GetOrdinal("mo_ta")) ? null : r.GetString(r.GetOrdinal("mo_ta")),
                DangApDung = r.GetBoolean(r.GetOrdinal("dang_ap_dung"))
            };

            private static AuditLogResponseDto MapAuditLog(SqlDataReader r) => new()
            {
                MaLichSu = r.GetInt32(r.GetOrdinal("ma_lich_su")),
                MaTheTap = r.IsDBNull(r.GetOrdinal("ma_the_tap")) ? null : r.GetInt32(r.GetOrdinal("ma_the_tap")),
                MaTheCode = r.IsDBNull(r.GetOrdinal("ma_the_code")) ? null : r.GetString(r.GetOrdinal("ma_the_code")),
                MaGoi = r.IsDBNull(r.GetOrdinal("ma_goi")) ? null : r.GetInt32(r.GetOrdinal("ma_goi")),
                TenGoi = r.IsDBNull(r.GetOrdinal("ten_goi")) ? null : r.GetString(r.GetOrdinal("ten_goi")),
                MaNguoiThucHien = r.GetInt32(r.GetOrdinal("ma_nguoi_thuc_hien")),
                TenNguoiThucHien = r.GetString(r.GetOrdinal("ten_nguoi_thuc_hien")),
                LoaiThaoTac = r.GetString(r.GetOrdinal("loai_thao_tac")),
                GiaTriCu = r.IsDBNull(r.GetOrdinal("gia_tri_cu")) ? null : r.GetString(r.GetOrdinal("gia_tri_cu")),
                GiaTriMoi = r.IsDBNull(r.GetOrdinal("gia_tri_moi")) ? null : r.GetString(r.GetOrdinal("gia_tri_moi")),
                LyDo = r.IsDBNull(r.GetOrdinal("ly_do")) ? null : r.GetString(r.GetOrdinal("ly_do")),
                ThoiGianThayDoi = r.GetDateTime(r.GetOrdinal("thoi_gian_thay_doi"))
            };
        }
    }


