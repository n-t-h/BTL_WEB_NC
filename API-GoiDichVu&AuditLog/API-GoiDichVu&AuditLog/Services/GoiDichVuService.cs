using API_GoiDichVu_AuditLog.Models;
using Microsoft.Data.SqlClient;

namespace API_GoiDichVu_AuditLog.Services
{
    public class GoiDichVuService
    {
        private readonly string _connectionString;

        public GoiDichVuService(IConfiguration config)
        {
            _connectionString = config.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Chưa cấu hình DefaultConnection trong appsettings.json");
        }

        public async Task<List<GoiDichVuResponse>> GetAllAsync(bool? dangApDung, string? loaiGoi)
        {
            var list = new List<GoiDichVuResponse>();
            var sql = @"SELECT ma_goi, ten_goi, loai_goi, thoi_han_ngay, so_buoi_pt, gia_tien, mo_ta, dang_ap_dung
                        FROM goi_dich_vu
                        WHERE (@dangApDung IS NULL OR dang_ap_dung = @dangApDung)
                          AND (@loaiGoi IS NULL OR loai_goi = @loaiGoi)
                        ORDER BY ma_goi DESC";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@dangApDung", (object?)dangApDung ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@loaiGoi", string.IsNullOrWhiteSpace(loaiGoi) ? DBNull.Value : loaiGoi);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(MapGoiDichVu(reader));
            }
            return list;
        }

        public async Task<GoiDichVuResponse?> GetByIdAsync(int id)
        {
            var sql = @"SELECT ma_goi, ten_goi, loai_goi, thoi_han_ngay, so_buoi_pt, gia_tien, mo_ta, dang_ap_dung
                        FROM goi_dich_vu
                        WHERE ma_goi = @id";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", id);

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapGoiDichVu(reader);
            }
            return null;
        }

        public async Task<int> CreateAsync(CreateUpdateGoiDichVuRequest req)
        {
            var sql = @"INSERT INTO goi_dich_vu (ten_goi, loai_goi, thoi_han_ngay, so_buoi_pt, gia_tien, mo_ta, dang_ap_dung)
                        OUTPUT INSERTED.ma_goi
                        VALUES (@tenGoi, @loaiGoi, @thoiHanNgay, @soBuoiPt, @giaTien, @moTa, @dangApDung)";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            AddGoiParams(cmd, req);

            var result = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(result);
        }

        public async Task<bool> UpdateAsync(int id, CreateUpdateGoiDichVuRequest req)
        {
            var sql = @"UPDATE goi_dich_vu
                        SET ten_goi = @tenGoi,
                            loai_goi = @loaiGoi,
                            thoi_han_ngay = @thoiHanNgay,
                            so_buoi_pt = @soBuoiPt,
                            gia_tien = @giaTien,
                            mo_ta = @moTa,
                            dang_ap_dung = @dangApDung
                        WHERE ma_goi = @id";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", id);
            AddGoiParams(cmd, req);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<bool> UpdateTrangThaiAsync(int id, bool dangApDung)
        {
            var sql = @"UPDATE goi_dich_vu
                        SET dang_ap_dung = @dangApDung
                        WHERE ma_goi = @id";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@dangApDung", dangApDung);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<List<AuditLogGoiResponse>> GetAuditLogAsync(int? maTheTap, string? loaiThaoTac)
        {
            var list = new List<AuditLogGoiResponse>();
            var sql = @"SELECT ma_lich_su, ma_the_tap, ma_nguoi_thuc_hien, loai_thao_tac,
                               gia_tri_cu, gia_tri_moi, ly_do, thoi_gian_thay_doi
                        FROM lich_su_thay_doi_goi
                        WHERE (@maTheTap IS NULL OR ma_the_tap = @maTheTap)
                          AND (@loaiThaoTac IS NULL OR loai_thao_tac = @loaiThaoTac)
                        ORDER BY thoi_gian_thay_doi DESC";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@maTheTap", (object?)maTheTap ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@loaiThaoTac", string.IsNullOrWhiteSpace(loaiThaoTac) ? DBNull.Value : loaiThaoTac);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new AuditLogGoiResponse
                {
                    MaLichSu = reader.GetInt32(0),
                    MaTheTap = reader.GetInt32(1),
                    MaNguoiThucHien = reader.GetInt32(2),
                    LoaiThaoTac = reader.GetString(3),
                    GiaTriCu = reader.IsDBNull(4) ? null : reader.GetString(4),
                    GiaTriMoi = reader.IsDBNull(5) ? null : reader.GetString(5),
                    LyDo = reader.IsDBNull(6) ? null : reader.GetString(6),
                    ThoiGianThayDoi = reader.GetDateTime(7)
                });
            }
            return list;
        }

        private static GoiDichVuResponse MapGoiDichVu(SqlDataReader reader) => new()
        {
            MaGoi = reader.GetInt32(0),
            TenGoi = reader.GetString(1),
            LoaiGoi = reader.GetString(2),
            ThoiHanNgay = reader.IsDBNull(3) ? null : reader.GetInt32(3),
            SoBuoiPt = reader.IsDBNull(4) ? null : reader.GetInt32(4),
            GiaTien = reader.GetDecimal(5),
            MoTa = reader.IsDBNull(6) ? null : reader.GetString(6),
            DangApDung = reader.GetBoolean(7)
        };

        private static void AddGoiParams(SqlCommand cmd, CreateUpdateGoiDichVuRequest req)
        {
            cmd.Parameters.AddWithValue("@tenGoi", req.TenGoi);
            cmd.Parameters.AddWithValue("@loaiGoi", req.LoaiGoi);
            cmd.Parameters.AddWithValue("@thoiHanNgay", (object?)req.ThoiHanNgay ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@soBuoiPt", (object?)req.SoBuoiPt ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@giaTien", req.GiaTien);
            cmd.Parameters.AddWithValue("@moTa", (object?)req.MoTa ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@dangApDung", req.DangApDung);
        }
    }
}