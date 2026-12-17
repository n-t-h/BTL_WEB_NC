using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;



var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer(); // <--- THÊM DÒNG NÀY
builder.Services.AddSwaggerGen();           // <--- THÊM DÒNG NÀY

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();   // <--- THÊM DÒNG NÀY
    app.UseSwaggerUI(); // <--- THÊM DÒNG NÀY
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();
app.Run();