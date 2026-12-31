using API_Code.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace API_Code.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly string _connectionString; // Biến lưu chuỗi SQL

        // Hàm khởi tạo
        public AuthController(IConfiguration configuration) // Iconfiguration dùng để đọc file appsettings.json
        {
            // Đọc dòng "DefaultConnection" trong mục "ConnectionStrings" của appsettings.json
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        [HttpPost("login")] // Đánh dấu hàm này dùng phương thức post và nối thêm đuôi / login -> api/Auth/login
        public IActionResult Login([FromBody] LoginRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.User) || string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new { message = "Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu" });
                // Nếu trống  trả về BadRequest mã lỗi (400) kèm thông báo 
            }
            try
            {
                using (SqlConnection con = new SqlConnection(_connectionString))
                {
                    con.Open(); // Mở cổng kết nối database

                    // Viết câu lệnh SQL lấy thông tin user theo tên đăng nhập (@username là tham số chống hack SQL Injection)
                    string query = @"
                        SELECT ma_nguoi_dung, ten_dang_nhap, mat_khau_ma_hoa, ho_ten, email, so_dien_thoai, vai_tro, trang_thai_hoat_dong
                        FROM nguoi_dung
                        WHERE ten_dang_nhap = @username";

                    // Tạo đối tượng SqlCommand để giữ câu lệnh SQL và gắn vào kết nối conn
                    using (SqlCommand cmd = new SqlCommand(query, con))
                    {
                        // Truyền giá trị thật người dùng nhập vào thay cho biến @username trong câu SQL
                        cmd.Parameters.AddWithValue("@username", request.User);

                        // Thực thi câu lệnh SELECT và trả kết quả về đối tượng reader (giống con trỏ đọc từng dòng)
                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            // reader.Read() tiến tới đọc dòng đầu tiên. Nếu không có dòng nào (sai tên đăng nhập) thì trả về false
                            if (!reader.Read())
                            {
                                // Trả về mã lỗi 401 (Unauthorized - không có quyền/sai thông tin)
                                return Unauthorized(new { message = "Sai tên đăng nhập hoặc mật khẩu" });
                            }

                            // Lấy vị trí cột 'trang_thai_hoat_dong' rồi đọc giá trị đúng/sai (BIT trong SQL -> bool trong C#)
                            bool isActive = reader.GetBoolean(reader.GetOrdinal("trang_thai_hoat_dong"));
                            if (!isActive) // Nếu trạng thái = false (tài khoản bị khóa)
                            {
                                // Trả về mã lỗi 403 (Forbidden - bị cấm truy cập)
                                return StatusCode(403, new { message = "Tài khoản đã bị khóa" });
                            }

                            // Đọc cột mật khẩu trong SQL ra và ép kiểu về chuỗi (nếu null thì lấy "")
                            string dbPassword = reader["mat_khau_ma_hoa"].ToString() ?? "";

                            // So sánh mật khẩu người dùng gửi lên với mật khẩu lưu trong SQL
                            if (request.Password != dbPassword)
                            {
                                // Nếu khác nhau -> báo lỗi 401
                                return Unauthorized(new { message = "Sai tên đăng nhập hoặc mật khẩu" });
                            }

                            // Nếu mọi thứ đều đúng -> trả về mã 200 (OK) kèm thông báo và thông tin user (không trả về mật khẩu)
                            return Ok(new
                            {
                                message = "Đăng nhập thành công",
                                user = new // Tạo một đối tượng JSON con chứa thông tin người dùng
                                {
                                    maNguoiDung = reader.GetInt32(reader.GetOrdinal("ma_nguoi_dung")), // Đọc số nguyên (INT) mã người dùng
                                    tenDangNhap = reader["ten_dang_nhap"].ToString(), // Đọc tên đăng nhập
                                    hoTen = reader["ho_ten"].ToString(), // Đọc họ tên
                                    email = reader["email"].ToString(), // Đọc email
                                    soDienThoai = reader["so_dien_thoai"].ToString(), // Đọc số điện thoại
                                    vaiTro = reader["vai_tro"].ToString() // Đọc vai trò (ADMIN / PT / HOI_VIEN)
                                }
                            });
                        }
                    }
                }
            }
            catch (Exception ex) // Nếu có lỗi bất ngờ (VD: sai tên Server SQL, chưa bật SQL...) sẽ rơi vào đây
            {
                // Trả về mã lỗi 500 (lỗi phía server) kèm nội dung lỗi chi tiết (ex.Message) để dễ sửa
                return StatusCode(500, new { message = "Lỗi kết nối SQL Server", detail = ex.Message });
            }
        }

        // ============================================================
        // 1. HÀM TẠO TÀI KHOẢN MỚI (POST: api/Auth/register)
        // ============================================================
        [HttpPost("register")]
        public IActionResult TaoRequest([FromBody] Taorequest request)
        {
            if (string.IsNullOrWhiteSpace(request.User) ||
                string.IsNullOrWhiteSpace(request.Password) ||
                string.IsNullOrWhiteSpace(request.HoTen) ||
                string.IsNullOrWhiteSpace(request.SoDienThoai) ||
                string.IsNullOrWhiteSpace(request.Email))
            {
                return BadRequest(new { message = "Vui lòng nhập đầy đủ thông tin tài khoản" });
            }

            string vaiTro = request.VaiTro.ToUpper();
            if (vaiTro != "ADMIN" && vaiTro != "PT" && vaiTro != "HOI_VIEN")
            {
                return BadRequest(new { message = "Vai trò chỉ được phép là: ADMIN, PT hoặc HOI_VIEN" });
            }

            try
            {
                using (SqlConnection con = new SqlConnection(_connectionString))
                {
                    con.Open();

                    // Dùng INSERT để THÊM dòng mới (không dùng SELECT của Login)
                    string query = @"
                        INSERT INTO nguoi_dung (ten_dang_nhap, mat_khau_ma_hoa, ho_ten, so_dien_thoai, email, vai_tro)
                        VALUES (@username, @password, @hoTen, @sdt, @email, @vaiTro);
                        SELECT SCOPE_IDENTITY();";

                    using (SqlCommand cmd = new SqlCommand(query, con))
                    {
                        cmd.Parameters.AddWithValue("@username", request.User);
                        cmd.Parameters.AddWithValue("@password", request.Password);
                        cmd.Parameters.AddWithValue("@hoTen", request.HoTen);
                        cmd.Parameters.AddWithValue("@sdt", request.SoDienThoai);
                        cmd.Parameters.AddWithValue("@email", request.Email);
                        cmd.Parameters.AddWithValue("@vaiTro", vaiTro);

                        int newUserId = Convert.ToInt32(cmd.ExecuteScalar());

                        return Ok(new
                        {
                            message = "Tạo tài khoản thành công",
                            maNguoiDung = newUserId,
                            tenDangNhap = request.User,
                            vaiTro = vaiTro
                        });
                    }
                }
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                return Conflict(new { message = "Tên đăng nhập, số điện thoại hoặc email đã tồn tại!" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Lỗi kết nối hoặc lỗi SQL", detail = ex.Message });
            }
        }

        // ============================================================
        // 2. HÀM XÓA TÀI KHOẢN (DELETE: api/Auth/delete/{id})
        // ============================================================
        [HttpDelete("delete/{id}")]
        public IActionResult DeleteUser(int id)
        {
            try
            {
                using (SqlConnection con = new SqlConnection(_connectionString))
                {
                    con.Open();

                    string query = "DELETE FROM nguoi_dung WHERE ma_nguoi_dung = @id";

                    using (SqlCommand cmd = new SqlCommand(query, con))
                    {
                        cmd.Parameters.AddWithValue("@id", id);

                        int rowsAffected = cmd.ExecuteNonQuery();

                        if (rowsAffected == 0)
                        {
                            return NotFound(new { message = $"Không tìm thấy tài khoản có mã = {id}" });
                        }

                        return Ok(new { message = $"Đã xóa thành công tài khoản có mã = {id}" });
                    }
                }
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return BadRequest(new { message = "Không thể xóa vì tài khoản này đang có dữ liệu liên quan ở bảng khác!" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Lỗi khi xóa tài khoản", detail = ex.Message });
            }
        }


        // Hàm tìm kiếm tài khoản
        [HttpGet("search/{id}")]
        public IActionResult SearchUser(int id)
        {
            try
            {
                using (SqlConnection con = new SqlConnection(_connectionString))
                {
                    con.Open();

                    string query = "SELECT ma_nguoi_dung , ten_dang_nhap , mat_khau_ma_hoa FROM nguoi_dung WHERE ma_nguoi_dung = @id";

                    using (SqlCommand cmd = new SqlCommand(query, con))
                    {
                        cmd.Parameters.AddWithValue("@id", id);

                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            if (!reader.Read())
                            {
                                return NotFound(new { message = $"Không tìm thấy tài khoản có mã = {id}" });
                            }
                            // đọc dữ liệu trả về json
                            var user = new
                            {
                                ma_nguoi_dung = reader["ma_nguoi_dung"],
                                ten_dang_nhap = reader["ten_dang_nhap"]
                            };
                            return Ok(new
                            {
                                message = "Tìm thấy tài khoản",
                               data = user
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Lỗi khi tìm kiếm tài khoản", detail = ex.Message });
            }
        }

    }
}

    

