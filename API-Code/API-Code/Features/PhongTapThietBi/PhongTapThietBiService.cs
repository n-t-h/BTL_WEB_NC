using System.Data;
using API_Code.Features.GoiDichVu;
using Microsoft.Data.SqlClient;

namespace API_Code.Features.PhongTapThietBi
{
    public class PhongTapThietBiService
    {
        private readonly string _connectionString;

        private static readonly HashSet<string> AllowedPhanLoai = new(StringComparer.OrdinalIgnoreCase)
        {
            "PHONG_TAP",
            "THIET_BI"
        };

        private static readonly HashSet<string> AllowedTrangThai = new(StringComparer.OrdinalIgnoreCase)
        {
            "HOAT_DONG",
            "BAO_TRI",
            "HONG"
        };

        private const string BaseSelectSql = @"
            SELECT
                ma_co_so,
                ten_phong_thiet_bi,
                phan_loai,
                suc_chua_toi_da,
                trang_thai
            FROM phong_tap_thiet_bi";

        public PhongTapThietBiService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Không tìm thấy chuỗi kết nối 'DefaultConnection'.");
        }

        public async Task<PagedResult<PhongTapThietBiDto>> GetAllAsync(PhongTapThietBiFilterRequest filter)
        {
            var page = filter.Page < 1 ? 1 : filter.Page;
            var pageSize = filter.PageSize < 1 ? 20 : (filter.PageSize > 100 ? 100 : filter.PageSize);
            var offset = (page - 1) * pageSize;

            string? normalizedPhanLoai = null;
            if (!string.IsNullOrWhiteSpace(filter.PhanLoai))
            {
                normalizedPhanLoai = NormalizePhanLoai(filter.PhanLoai);
            }

            string? normalizedTrangThai = null;
            if (!string.IsNullOrWhiteSpace(filter.TrangThai))
            {
                normalizedTrangThai = NormalizeTrangThai(filter.TrangThai);
            }

            var conditions = new List<string>();
            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                conditions.Add("ten_phong_thiet_bi LIKE @kw");
            }
            if (normalizedPhanLoai is not null)
            {
                conditions.Add("phan_loai = @phanLoai");
            }
            if (normalizedTrangThai is not null)
            {
                conditions.Add("trang_thai = @trangThai");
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
                if (normalizedPhanLoai is not null)
                {
                    cmd.Parameters.Add("@phanLoai", SqlDbType.VarChar, 20).Value = normalizedPhanLoai;
                }
                if (normalizedTrangThai is not null)
                {
                    cmd.Parameters.Add("@trangThai", SqlDbType.VarChar, 20).Value = normalizedTrangThai;
                }
            }

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            var countSql = $@"
                SELECT COUNT(*)
                FROM phong_tap_thiet_bi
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
                ORDER BY ma_co_so DESC
                OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";

            var items = new List<PhongTapThietBiDto>();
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

            return new PagedResult<PhongTapThietBiDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<PhongTapThietBiDto> GetByIdAsync(int maCoSo)
        {
            var sql = $"{BaseSelectSql} WHERE ma_co_so = @maCoSo;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@maCoSo", SqlDbType.Int).Value = maCoSo;

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new BusinessException($"Không tìm thấy phòng tập/thiết bị có mã = {maCoSo}.", 404);
            }

            return MapToDto(reader);
        }

        public async Task<PhongTapThietBiDto> CreateAsync(CreatePhongTapThietBiRequest req)
        {
            var phanLoai = NormalizePhanLoai(req.PhanLoai);
            var trangThai = NormalizeTrangThai(req.TrangThai);

            const string insertSql = @"
                INSERT INTO phong_tap_thiet_bi (ten_phong_thiet_bi, phan_loai, suc_chua_toi_da, trang_thai)
                VALUES (@tenPhongThietBi, @phanLoai, @sucChuaToiDa, @trangThai);
                SELECT CAST(SCOPE_IDENTITY() AS INT);";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            int newId;
            await using (var cmd = new SqlCommand(insertSql, conn))
            {
                cmd.Parameters.Add("@tenPhongThietBi", SqlDbType.NVarChar, 100).Value = req.TenPhongThietBi.Trim();
                cmd.Parameters.Add("@phanLoai", SqlDbType.VarChar, 20).Value = phanLoai;
                cmd.Parameters.Add("@sucChuaToiDa", SqlDbType.Int).Value = req.SucChuaToiDa;
                cmd.Parameters.Add("@trangThai", SqlDbType.VarChar, 20).Value = trangThai;

                newId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
            }

            return await GetByIdAsync(newId);
        }

        public async Task<PhongTapThietBiDto> UpdateAsync(int maCoSo, UpdatePhongTapThietBiRequest req)
        {
            var phanLoai = NormalizePhanLoai(req.PhanLoai);
            var trangThai = NormalizeTrangThai(req.TrangThai);

            const string updateSql = @"
                UPDATE phong_tap_thiet_bi
                SET ten_phong_thiet_bi = @tenPhongThietBi,
                    phan_loai = @phanLoai,
                    suc_chua_toi_da = @sucChuaToiDa,
                    trang_thai = @trangThai
                WHERE ma_co_so = @maCoSo;";

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(updateSql, conn);
            cmd.Parameters.Add("@maCoSo", SqlDbType.Int).Value = maCoSo;
            cmd.Parameters.Add("@tenPhongThietBi", SqlDbType.NVarChar, 100).Value = req.TenPhongThietBi.Trim();
            cmd.Parameters.Add("@phanLoai", SqlDbType.VarChar, 20).Value = phanLoai;
            cmd.Parameters.Add("@sucChuaToiDa", SqlDbType.Int).Value = req.SucChuaToiDa;
            cmd.Parameters.Add("@trangThai", SqlDbType.VarChar, 20).Value = trangThai;

            var affected = await cmd.ExecuteNonQueryAsync();
            if (affected == 0)
            {
                throw new BusinessException($"Không tìm thấy phòng tập/thiết bị có mã = {maCoSo}.", 404);
            }

            return await GetByIdAsync(maCoSo);
        }

        public async Task<PhongTapThietBiDto> SetTrangThaiAsync(int maCoSo, string trangThai)
        {
            var normalized = NormalizeTrangThai(trangThai);

            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            string? currentTrangThai;
            const string getSql = "SELECT trang_thai FROM phong_tap_thiet_bi WHERE ma_co_so = @maCoSo;";
            await using (var getCmd = new SqlCommand(getSql, conn))
            {
                getCmd.Parameters.Add("@maCoSo", SqlDbType.Int).Value = maCoSo;
                var result = await getCmd.ExecuteScalarAsync();
                if (result is null || result == DBNull.Value)
                {
                    throw new BusinessException($"Không tìm thấy phòng tập/thiết bị có mã = {maCoSo}.", 404);
                }
                currentTrangThai = result.ToString();
            }

            if (string.Equals(currentTrangThai, normalized, StringComparison.OrdinalIgnoreCase))
            {
                throw new BusinessException($"Phòng tập/thiết bị hiện đã ở trạng thái {normalized}.", 409);
            }

            const string updateSql = @"
                UPDATE phong_tap_thiet_bi
                SET trang_thai = @trangThai
                WHERE ma_co_so = @maCoSo;";

            await using (var updateCmd = new SqlCommand(updateSql, conn))
            {
                updateCmd.Parameters.Add("@maCoSo", SqlDbType.Int).Value = maCoSo;
                updateCmd.Parameters.Add("@trangThai", SqlDbType.VarChar, 20).Value = normalized;
                await updateCmd.ExecuteNonQueryAsync();
            }

            return await GetByIdAsync(maCoSo);
        }

        private static string NormalizePhanLoai(string raw)
        {
            var value = raw.Trim().ToUpperInvariant();
            if (!AllowedPhanLoai.Contains(value))
            {
                throw new BusinessException(
                    "Phân loại không hợp lệ. Chỉ nhận PHONG_TAP hoặc THIET_BI.", 400);
            }
            return value;
        }

        private static string NormalizeTrangThai(string raw)
        {
            var value = raw.Trim().ToUpperInvariant();
            if (!AllowedTrangThai.Contains(value))
            {
                throw new BusinessException(
                    "Trạng thái không hợp lệ. Chỉ nhận HOAT_DONG, BAO_TRI hoặc HONG.", 400);
            }
            return value;
        }

        private static PhongTapThietBiDto MapToDto(SqlDataReader reader)
        {
            var ordTrangThai = reader.GetOrdinal("trang_thai");

            return new PhongTapThietBiDto
            {
                MaCoSo = reader.GetInt32(reader.GetOrdinal("ma_co_so")),
                TenPhongThietBi = reader.GetString(reader.GetOrdinal("ten_phong_thiet_bi")),
                PhanLoai = reader.GetString(reader.GetOrdinal("phan_loai")),
                SucChuaToiDa = reader.GetInt32(reader.GetOrdinal("suc_chua_toi_da")),
                TrangThai = reader.IsDBNull(ordTrangThai) ? "HOAT_DONG" : reader.GetString(ordTrangThai)
            };
        }
    }
}