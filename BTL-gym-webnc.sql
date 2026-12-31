-- ============================================================================
-- HỆ THỐNG QUẢN LÝ TRUNG TÂM THỂ DỤC - FITNESS (GYM MANAGEMENT)



CREATE DATABASE quan_ly_phong_gym 
USE quan_ly_phong_gym;

-- ============================================================================
-- 1. NHÓM BẢNG NGƯỜI DÙNG & PHÂN QUYỀN
-- ============================================================================

-- Bảng 1: Người Dùng
CREATE TABLE nguoi_dung (
    ma_nguoi_dung INT IDENTITY(1,1) PRIMARY KEY,
    ten_dang_nhap VARCHAR(50) NOT NULL UNIQUE,
    mat_khau_ma_hoa VARCHAR(255) NOT NULL,
    ho_ten NVARCHAR(100) NOT NULL,
    so_dien_thoai VARCHAR(15) NOT NULL UNIQUE,
    email VARCHAR(100) NOT NULL UNIQUE,
    vai_tro VARCHAR(20) NOT NULL CHECK (vai_tro IN ('ADMIN', 'PT', 'HOI_VIEN')),
    trang_thai_hoat_dong BIT DEFAULT 1,
    ngay_tao DATETIME2 DEFAULT GETDATE()
);
GO

-- Bảng 2: Hội Viên
CREATE TABLE hoi_vien (
    ma_hoi_vien INT IDENTITY(1,1) PRIMARY KEY,
    ma_nguoi_dung INT NOT NULL UNIQUE,
    ma_the_code VARCHAR(20) NOT NULL UNIQUE, -- VD: HV-2026-001
    ma_qr_token VARCHAR(255) NOT NULL UNIQUE, -- Chuỗi định danh quét QR
    ngay_sinh DATE NULL,
    gioi_tinh NVARCHAR(10) DEFAULT N'KHAC' CHECK (gioi_tinh IN (N'NAM', N'NU', N'KHAC')),
    lien_he_khan_cap NVARCHAR(100) NULL,
    CONSTRAINT fk_hoi_vien_nguoi_dung FOREIGN KEY (ma_nguoi_dung) REFERENCES nguoi_dung(ma_nguoi_dung) ON DELETE CASCADE
);
GO

-- Bảng 3: Huấn Luyện Viên PT
CREATE TABLE huan_luyen_vien (
    ma_pt INT IDENTITY(1,1) PRIMARY KEY,
    ma_nguoi_dung INT NOT NULL UNIQUE,
    chuyen_mon NVARCHAR(150) NOT NULL,
    so_nam_kinh_nghiem INT DEFAULT 0,
    gia_thue_theo_gio DECIMAL(12, 2) NOT NULL DEFAULT 0.00,
    trang_thai VARCHAR(20) DEFAULT 'SAN_SANG' CHECK (trang_thai IN ('SAN_SANG', 'DANG_BAN', 'NGHI_VIEC')),
    CONSTRAINT fk_pt_nguoi_dung FOREIGN KEY (ma_nguoi_dung) REFERENCES nguoi_dung(ma_nguoi_dung) ON DELETE CASCADE
);
GO

-- ============================================================================
-- 2. NHÓM BẢNG GÓI DỊCH VỤ, THẺ TẬP & LỊCH SỬ AUDIT
-- ============================================================================

-- Bảng 4: Gói Dịch Vụ
CREATE TABLE goi_dich_vu (
    ma_goi INT IDENTITY(1,1) PRIMARY KEY,
    ten_goi NVARCHAR(100) NOT NULL,
    loai_goi VARCHAR(20) NOT NULL CHECK (loai_goi IN ('THEO_THANG', 'THEO_NAM', 'COMBO_PT')),
    thoi_han_ngay INT NOT NULL,
    so_buoi_pt INT NOT NULL DEFAULT 0,
    don_gia DECIMAL(12, 2) NOT NULL,
    mo_ta NVARCHAR(MAX) NULL,
    dang_ap_dung BIT DEFAULT 1,
    CONSTRAINT chk_don_gia CHECK (don_gia >= 0),
    CONSTRAINT chk_thoi_han CHECK (thoi_han_ngay > 0)
);
GO

-- Bảng 5: Thẻ Tập
CREATE TABLE the_tap (
    ma_the_tap INT IDENTITY(1,1) PRIMARY KEY,
    ma_hoi_vien INT NOT NULL,
    ma_goi INT NOT NULL,
    ngay_bat_dau DATE NOT NULL,
    ngay_het_han DATE NOT NULL,
    so_buoi_con_lai INT NOT NULL DEFAULT 0,
    trang_thai VARCHAR(20) DEFAULT 'CHO_KICH_HOAT' CHECK (trang_thai IN ('CHO_KICH_HOAT', 'DANG_HOAT_DONG', 'HET_HAN', 'BAO_LUU')),
    ngay_tao DATETIME2 DEFAULT GETDATE(),
    CONSTRAINT fk_the_tap_hoi_vien FOREIGN KEY (ma_hoi_vien) REFERENCES hoi_vien(ma_hoi_vien) ON DELETE CASCADE,
    CONSTRAINT fk_the_tap_goi FOREIGN KEY (ma_goi) REFERENCES goi_dich_vu(ma_goi),
    CONSTRAINT chk_ngay_the_tap CHECK (ngay_het_han >= ngay_bat_dau)
);
GO

-- Bảng 6: Lịch Sử Thay Đổi Gói (Audit Log)
CREATE TABLE lich_su_thay_doi_goi (
    ma_lich_su INT IDENTITY(1,1) PRIMARY KEY,
    ma_the_tap INT NOT NULL,
    ma_nguoi_thuc_hien INT NOT NULL,
    loai_thao_tac VARCHAR(20) NOT NULL CHECK (loai_thao_tac IN ('TAO_MOI', 'GIA_HAN', 'BAO_LUU', 'NANG_CAP', 'HUY_THE')),
    gia_tri_cu NVARCHAR(MAX) NULL,
    gia_tri_moi NVARCHAR(MAX) NULL,
    ly_do NVARCHAR(255) NULL,
    thoi_gian_thay_doi DATETIME2 DEFAULT GETDATE(),
    CONSTRAINT fk_audit_the_tap FOREIGN KEY (ma_the_tap) REFERENCES the_tap(ma_the_tap) ON DELETE CASCADE,
    CONSTRAINT fk_audit_nguoi_dung FOREIGN KEY (ma_nguoi_thuc_hien) REFERENCES nguoi_dung(ma_nguoi_dung)
);
GO

-- ============================================================================
-- 3. NHÓM BẢNG PHÒNG TẬP, LỊCH HẸN PT, BUỔI TẬP & CHECK-IN QR
-- ============================================================================

-- Bảng 7: Phòng Tập & Thiết Bị
CREATE TABLE phong_tap_thiet_bi (
    ma_co_so INT IDENTITY(1,1) PRIMARY KEY,
    ten_phong_thiet_bi NVARCHAR(100) NOT NULL,
    phan_loai VARCHAR(20) NOT NULL CHECK (phan_loai IN ('PHONG_TAP', 'THIET_BI')),
    suc_chua_toi_da INT NOT NULL DEFAULT 1,
    trang_thai VARCHAR(20) DEFAULT 'HOAT_DONG' CHECK (trang_thai IN ('HOAT_DONG', 'BAO_TRI', 'HONG'))
);
GO

-- Bảng 8: Lịch Đặt Tập PT
CREATE TABLE lich_tap_pt (
    ma_lich_tap INT IDENTITY(1,1) PRIMARY KEY,
    ma_hoi_vien INT NOT NULL,
    ma_pt INT NOT NULL,
    ma_co_so INT NOT NULL,
    thoi_gian_bat_dau DATETIME2 NOT NULL,
    thoi_gian_ket_thuc DATETIME2 NOT NULL,
    trang_thai VARCHAR(20) DEFAULT 'CHO_DUYET' CHECK (trang_thai IN ('CHO_DUYET', 'DA_XAC_NHAN', 'HOAN_THANH', 'DA_HUY')),
    ly_do_huy NVARCHAR(255) NULL,
    ngay_tao DATETIME2 DEFAULT GETDATE(),
    CONSTRAINT fk_lich_hoi_vien FOREIGN KEY (ma_hoi_vien) REFERENCES hoi_vien(ma_hoi_vien),
    CONSTRAINT fk_lich_pt FOREIGN KEY (ma_pt) REFERENCES huan_luyen_vien(ma_pt),
    CONSTRAINT fk_lich_co_so FOREIGN KEY (ma_co_so) REFERENCES phong_tap_thiet_bi(ma_co_so),
    CONSTRAINT chk_thoi_gian_lich CHECK (thoi_gian_ket_thuc > thoi_gian_bat_dau)
);
GO

-- Bảng 9: Nhật Ký Buổi Tập
CREATE TABLE buoi_tap (
    ma_buoi_tap INT IDENTITY(1,1) PRIMARY KEY,
    ma_lich_tap INT NOT NULL UNIQUE,
    thoi_gian_diem_danh DATETIME2 NOT NULL,
    noi_dung_bai_tap NVARCHAR(255) NULL,
    ghi_chu_cua_pt NVARCHAR(MAX) NULL,
    danh_gia_sao INT NULL CHECK (danh_gia_sao BETWEEN 1 AND 5),
    CONSTRAINT fk_buoi_tap_lich FOREIGN KEY (ma_lich_tap) REFERENCES lich_tap_pt(ma_lich_tap) ON DELETE CASCADE
);
GO

-- Bảng 10: Lịch Sử Check-in (Quét QR Code)
CREATE TABLE lich_su_checkin (
    ma_checkin INT IDENTITY(1,1) PRIMARY KEY,
    ma_hoi_vien INT NOT NULL,
    gio_vao DATETIME2 NOT NULL DEFAULT GETDATE(),
    gio_ra DATETIME2 NULL,
    phuong_thuc_quet VARCHAR(20) DEFAULT 'MA_QR' CHECK (phuong_thuc_quet IN ('MA_QR', 'THU_CONG')),
    hop_le BIT NOT NULL, -- 1: Hợp lệ, 0: Hết hạn/khóa
    ghi_chu NVARCHAR(255) NULL,
    CONSTRAINT fk_checkin_hoi_vien FOREIGN KEY (ma_hoi_vien) REFERENCES hoi_vien(ma_hoi_vien)
);
GO

-- ============================================================================
-- 4. NHÓM BẢNG HÓA ĐƠN & THANH TOÁN
-- ============================================================================

-- Bảng 11: Hóa Đơn
CREATE TABLE hoa_don (
    ma_hoa_don INT IDENTITY(1,1) PRIMARY KEY,
    so_hoa_don VARCHAR(30) NOT NULL UNIQUE,
    ma_hoi_vien INT NOT NULL,
    ma_the_tap INT NOT NULL,
    tong_tien_goc DECIMAL(12, 2) NOT NULL,
    giam_gia DECIMAL(12, 2) NOT NULL DEFAULT 0.00,
    thanh_tien DECIMAL(12, 2) NOT NULL,
    trang_thai_thanh_toan VARCHAR(20) DEFAULT 'CHUA_THANH_TOAN' CHECK (trang_thai_thanh_toan IN ('CHUA_THANH_TOAN', 'DA_THANH_TOAN', 'DA_HUY')),
    ngay_tao DATETIME2 DEFAULT GETDATE(),
    CONSTRAINT fk_hoa_don_hoi_vien FOREIGN KEY (ma_hoi_vien) REFERENCES hoi_vien(ma_hoi_vien),
    CONSTRAINT fk_hoa_don_the_tap FOREIGN KEY (ma_the_tap) REFERENCES the_tap(ma_the_tap),
    CONSTRAINT chk_thanh_tien CHECK (thanh_tien >= 0)
);
GO

-- Bảng 12: Giao Dịch Thanh Toán
CREATE TABLE thanh_toan (
    ma_giao_dich INT IDENTITY(1,1) PRIMARY KEY,
    ma_hoa_don INT NOT NULL,
    so_tien_da_tra DECIMAL(12, 2) NOT NULL,
    hinh_thuc_thanh_toan VARCHAR(20) NOT NULL CHECK (hinh_thuc_thanh_toan IN ('TIEN_MAT', 'CHUYEN_KHOAN', 'VNPAY', 'MOMO')),
    ma_tham_chieu_ngan_hang VARCHAR(100) NULL UNIQUE,
    thoi_gian_thanh_toan DATETIME2 DEFAULT GETDATE(),
    CONSTRAINT fk_thanh_toan_hoa_don FOREIGN KEY (ma_hoa_don) REFERENCES hoa_don(ma_hoa_don) ON DELETE CASCADE,
    CONSTRAINT chk_so_tien_tra CHECK (so_tien_da_tra > 0)
);
GO

-- ============================================================================
-- 5. INDEX TỐI ƯU & TRIGGER TỰ ĐỘNG (CHUẨN T-SQL)
-- ============================================================================

CREATE INDEX idx_the_tap_het_han ON the_tap(trang_thai, ngay_het_han);
CREATE INDEX idx_lich_pt_thoi_gian ON lich_tap_pt(ma_pt, thoi_gian_bat_dau, thoi_gian_ket_thuc);
CREATE INDEX idx_checkin_hoi_vien ON lich_su_checkin(ma_hoi_vien, gio_vao);
GO

-- Trigger: Tự động cập nhật trạng thái Hóa đơn thành DA_THANH_TOAN khi trả đủ tiền
CREATE TRIGGER trg_sau_khi_thanh_toan
ON thanh_toan
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE hd
    SET hd.trang_thai_thanh_toan = 'DA_THANH_TOAN'
    FROM hoa_don hd
    INNER JOIN (
        SELECT ma_hoa_don, SUM(so_tien_da_tra) AS tong_da_tra
        FROM thanh_toan
        WHERE ma_hoa_don IN (SELECT DISTINCT ma_hoa_don FROM inserted)
        GROUP BY ma_hoa_don
    ) tt ON hd.ma_hoa_don = tt.ma_hoa_don
    WHERE tt.tong_da_tra >= hd.thanh_tien;
END;
GO

-- ============================================================================
-- 6. VIEW BÁO CÁO & CẢNH BÁO
-- ============================================================================

-- View 1: Danh sách thẻ tập sắp hết hạn trong vòng 7 ngày tới
CREATE VIEW v_the_tap_sap_het_han AS
SELECT 
    tt.ma_the_tap,
    hv.ma_the_code,
    nd.ho_ten,
    nd.so_dien_thoai,
    nd.email,
    gdv.ten_goi,
    tt.ngay_bat_dau,
    tt.ngay_het_han,
    DATEDIFF(DAY, CAST(GETDATE() AS DATE), tt.ngay_het_han) AS so_ngay_con_lai
FROM the_tap tt
JOIN hoi_vien hv ON tt.ma_hoi_vien = hv.ma_hoi_vien
JOIN nguoi_dung nd ON hv.ma_nguoi_dung = nd.ma_nguoi_dung
JOIN goi_dich_vu gdv ON tt.ma_goi = gdv.ma_goi
WHERE tt.trang_thai = 'DANG_HOAT_DONG' 
  AND DATEDIFF(DAY, CAST(GETDATE() AS DATE), tt.ngay_het_han) BETWEEN 0 AND 7;
GO

-- View 2: Báo cáo doanh thu theo tháng
CREATE VIEW v_doanh_thu_theo_thang AS
SELECT 
    FORMAT(thoi_gian_thanh_toan, 'yyyy-MM') AS thang,
    COUNT(ma_giao_dich) AS tong_so_giao_dich,
    SUM(so_tien_da_tra) AS tong_doanh_thu
FROM thanh_toan
GROUP BY FORMAT(thoi_gian_thanh_toan, 'yyyy-MM');
GO

-- ============================================================================
-- 7. DỮ LIỆU MẪU (SEED DATA) ĐỂ DEMO
-- ============================================================================

INSERT INTO nguoi_dung (ten_dang_nhap, mat_khau_ma_hoa, ho_ten, so_dien_thoai, email, vai_tro) VALUES
('admin01', '$2a$10$hashedpasswordadmin', N'Nguyễn Văn Quyết', '0912188636', 'admin@gymfit.vn', 'ADMIN'),
('pt_dong', '$2a$10$hashedpasswordpt01', N'Nguyễn Hữu Đông', '0987654321', 'dong.pt@gymfit.vn', 'PT'),
('pt_thinh', '$2a$10$hashedpasswordpt02', N'Đàm Quang Thịnh', '0988111222', 'thinh.pt@gymfit.vn', 'PT'),
('hv_bao', '$2a$10$hashedpasswordhv01', N'Mai Hoàng Thái Bảo', '0911222333', 'bao.hv@gmail.com', 'HOI_VIEN'),
('hv_lan', '$2a$10$hashedpasswordhv02', N'Trần Ngọc Lan', '0933444555', 'lan.tran@gmail.com', 'HOI_VIEN');
GO

INSERT INTO huan_luyen_vien (ma_nguoi_dung, chuyen_mon, so_nam_kinh_nghiem, gia_thue_theo_gio, trang_thai) VALUES
(2, N'Tăng cơ giảm mỡ & Bodybuilding', 4, 350000.00, 'SAN_SANG'),
(3, N'Yoga trị liệu & Pilates', 3, 300000.00, 'SAN_SANG');
GO

INSERT INTO hoi_vien (ma_nguoi_dung, ma_the_code, ma_qr_token, ngay_sinh, gioi_tinh, lien_he_khan_cap) VALUES
(4, 'HV-2026-001', 'QR_GYM_BAO_2026001', '2003-05-15', N'NAM', N'0909888777 - Gia đình'),
(5, 'HV-2026-002', 'QR_GYM_LAN_2026002', '2004-09-20', N'NU', N'0909111222 - Anh trai');
GO

INSERT INTO goi_dich_vu (ten_goi, loai_goi, thoi_han_ngay, so_buoi_pt, don_gia, mo_ta) VALUES
(N'Gói Tập Tự Do 1 Tháng', 'THEO_THANG', 30, 0, 500000.00, N'Sử dụng toàn bộ máy tập trong 30 ngày'),
(N'Gói Hội Viên Năm (12 Tháng)', 'THEO_NAM', 365, 0, 4800000.00, N'Tiết kiệm 20% so với đóng lẻ từng tháng'),
(N'Gói VIP 3 Tháng + 12 Buổi PT 1:1', 'COMBO_PT', 90, 12, 4200000.00, N'Kèm PT 1:1 và đo chỉ số InBody định kỳ');
GO

INSERT INTO phong_tap_thiet_bi (ten_phong_thiet_bi, phan_loai, suc_chua_toi_da, trang_thai) VALUES
(N'Khu Tập Tạ Tự Do (Tầng 1)', 'PHONG_TAP', 30, 'HOAT_DONG'),
(N'Phòng Studio Yoga & GroupX (Tầng 2)', 'PHONG_TAP', 15, 'HOAT_DONG'),
(N'Giàn Khung Gánh Tạ Đa Năng #01', 'THIET_BI', 1, 'HOAT_DONG');
GO

INSERT INTO the_tap (ma_hoi_vien, ma_goi, ngay_bat_dau, ngay_het_han, so_buoi_con_lai, trang_thai) VALUES
(1, 3, '2026-12-01', '2027-03-01', 11, 'DANG_HOAT_DONG'),
(2, 1, '2026-11-14', '2026-12-14', 0, 'DANG_HOAT_DONG');
GO

INSERT INTO lich_su_thay_doi_goi (ma_the_tap, ma_nguoi_thuc_hien, loai_thao_tac, gia_tri_moi, ly_do) VALUES
(1, 1, 'TAO_MOI', N'{"goi": "Gói VIP 3 Tháng + 12 Buổi PT", "trang_thai": "DANG_HOAT_DONG"}', N'Đăng ký hội viên mới tại quầy'),
(2, 1, 'TAO_MOI', N'{"goi": "Gói Tập Tự Do 1 Tháng", "trang_thai": "DANG_HOAT_DONG"}', N'Đăng ký hội viên mới tại quầy');
GO

INSERT INTO hoa_don (so_hoa_don, ma_hoi_vien, ma_the_tap, tong_tien_goc, giam_gia, thanh_tien, trang_thai_thanh_toan) VALUES
('HD-20261201-001', 1, 1, 4200000.00, 200000.00, 4000000.00, 'CHUA_THANH_TOAN'),
('HD-20261114-002', 2, 2, 500000.00, 0.00, 500000.00, 'CHUA_THANH_TOAN');
GO

INSERT INTO thanh_toan (ma_hoa_don, so_tien_da_tra, hinh_thuc_thanh_toan, ma_tham_chieu_ngan_hang) VALUES
(1, 4000000.00, 'CHUYEN_KHOAN', 'VCB9988112233'),
(2, 500000.00, 'TIEN_MAT', 'TM2026111402');
GO

INSERT INTO lich_tap_pt (ma_hoi_vien, ma_pt, ma_co_so, thoi_gian_bat_dau, thoi_gian_ket_thuc, trang_thai) VALUES
(1, 1, 1, '2026-12-08 17:00:00', '2026-12-08 18:00:00', 'HOAN_THANH'),
(1, 1, 3, '2026-12-11 17:00:00', '2026-12-11 18:00:00', 'DA_XAC_NHAN');
GO

INSERT INTO buoi_tap (ma_lich_tap, thoi_gian_diem_danh, noi_dung_bai_tap, ghi_chu_cua_pt, danh_gia_sao) VALUES
(1, '2026-12-08 16:55:00', N'Tập Ngực & Tay sau (Bench Press, Dips)', N'Thể lực tốt, nâng mức tạ đòn lên 40kg', 5);
GO

INSERT INTO lich_su_checkin (ma_hoi_vien, gio_vao, gio_ra, phuong_thuc_quet, hop_le, ghi_chu) VALUES
(1, '2026-12-08 16:50:00', '2026-12-08 18:15:00', 'MA_QR', 1, N'Hợp lệ - Còn 82 ngày'),
(2, '2026-12-10 08:30:00', NULL, 'MA_QR', 1, N'Hợp lệ - Cảnh báo còn 4 ngày hết hạn');
GO



USE quan_ly_phong_gym;
GO

DECLARE @chkName NVARCHAR(128);
DECLARE @sql NVARCHAR(MAX);

-- Tìm đúng CHECK constraint cũ trên cột loai_thao_tac (bỏ qua constraint mới)
SELECT TOP 1 @chkName = cc.name
FROM sys.check_constraints cc
INNER JOIN sys.columns c
    ON cc.parent_object_id = c.object_id
   AND cc.parent_column_id = c.column_id
WHERE cc.parent_object_id = OBJECT_ID('lich_su_thay_doi_goi')
  AND c.name = 'loai_thao_tac'
  AND cc.name <> 'chk_audit_loai_thao_tac';

IF @chkName IS NOT NULL
BEGIN
    SET @sql = N'ALTER TABLE lich_su_thay_doi_goi DROP CONSTRAINT ' + QUOTENAME(@chkName) + N';';
    EXEC sp_executesql @sql;
END
GO

-- Chỉ tạo lại constraint mới nếu bước trước chưa kịp tạo
IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'chk_audit_loai_thao_tac'
      AND parent_object_id = OBJECT_ID('lich_su_thay_doi_goi')
)
BEGIN
    ALTER TABLE lich_su_thay_doi_goi
    ADD CONSTRAINT chk_audit_loai_thao_tac
    CHECK (loai_thao_tac IN (
        'TAO_MOI', 'GIA_HAN', 'BAO_LUU', 'NANG_CAP', 'HUY_THE',
        'TAO_GOI', 'SUA_GOI', 'NGUNG_GOI', 'KICH_HOAT_GOI'
    ));
END
GO

SELECT name, definition
FROM sys.check_constraints
WHERE parent_object_id = OBJECT_ID('lich_su_thay_doi_goi');

select * from nguoi_dung;



SELECT t.name AS bang, c.name AS cot, ty.name AS kieu, c.is_nullable
FROM sys.tables t
JOIN sys.columns c ON t.object_id = c.object_id
JOIN sys.types ty ON c.user_type_id = ty.user_type_id
WHERE t.name IN ('hoa_don', 'thanh_toan', 'lich_su_thay_doi_goi')
ORDER BY t.name, c.column_id;

SELECT OBJECT_NAME(parent_object_id) AS bang, name, definition
FROM sys.check_constraints
WHERE OBJECT_NAME(parent_object_id) IN ('hoa_don', 'thanh_toan', 'lich_su_thay_doi_goi');