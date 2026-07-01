var builder = WebApplication.CreateBuilder(args);

// إضافة خدمات MVC (Controllers + Views)
builder.Services.AddControllersWithViews();

var app = builder.Build();

// إعدادات بيئة الإنتاج
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Chat/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles(); // لتقديم ملفات wwwroot (js, css)

app.UseRouting();

app.UseAuthorization();

// المسار الافتراضي: يوجه المستخدم مباشرة إلى ChatController/Index
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Chat}/{action=Index}/{id?}");

app.Run();
