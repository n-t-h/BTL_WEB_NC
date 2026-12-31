using API_Code.Features.BuoiTap;
using API_Code.Features.CheckIn;
using API_Code.Features.GoiDichVu;
using API_Code.Features.HoaDon;
using API_Code.Features.HoiVien;
using API_Code.Features.HuanLuyenVien;
using API_Code.Features.LichTapPt;
using API_Code.Features.PhongTapThietBi;
using API_Code.Features.ThanhToan;
using API_Code.Features.TheTap;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddScoped<GoiDichVuService>();
builder.Services.AddScoped<HoiVienService>();
builder.Services.AddScoped<TheTapService>();
builder.Services.AddScoped<HuanLuyenVienService>();
builder.Services.AddScoped<PhongTapThietBiService>();
builder.Services.AddScoped<CheckInService>();
builder.Services.AddScoped<LichTapPtService>();
builder.Services.AddScoped<BuoiTapService>();
builder.Services.AddScoped<HoaDonService>();
builder.Services.AddScoped<ThanhToanService>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();
app.Run();