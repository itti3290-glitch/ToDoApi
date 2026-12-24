using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using TodoApi;

var builder = WebApplication.CreateBuilder(args);

// Render gives the port in the PORT environment variable.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

// ---------- Database ----------
// Locally the connection string comes from appsettings.json.
// In Render it comes from the environment variable ConnectionStrings__ToDoDB (overrides appsettings.json).
var connectionString = builder.Configuration.GetConnectionString("ToDoDB");

builder.Services.AddDbContext<ToDoDbContext>(options =>
    options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 0))));

// ---------- CORS: open to every client ----------
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

// ---------- JWT ----------
// The signing key comes from configuration: appsettings.Development.json locally,
// the environment variable Jwt__Key in Render.
var jwtKey = builder.Configuration["Jwt:Key"];
byte[] keyBytes;
if (string.IsNullOrWhiteSpace(jwtKey))
{
    // No key configured: use a random key for this run (users log in again after a restart).
    keyBytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
    Console.WriteLine("WARNING: Jwt:Key is not set - using a random key. Set the Jwt__Key environment variable.");
}
else
{
    // Any length works: SHA-256 turns the configured value into a 256-bit key.
    keyBytes = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(jwtKey.Trim()));
}
var signingKey = new SymmetricSecurityKey(keyBytes);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey
        };
    });
builder.Services.AddAuthorization();

// ---------- Swagger (with a JWT "Authorize" button) ----------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "ToDo API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the token returned by /login"
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

app.UseCors();

app.UseSwagger();
app.UseSwaggerUI();

app.UseAuthentication();
app.UseAuthorization();

var passwordHasher = new PasswordHasher<User>();

string CreateToken(User user)
{
    var claims = new[]
    {
        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new Claim(ClaimTypes.Name, user.Username)
    };

    var token = new JwtSecurityToken(
        claims: claims,
        expires: DateTime.UtcNow.AddHours(8),
        signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));

    return new JwtSecurityTokenHandler().WriteToken(token);
}

app.MapGet("/", () => "ToDo API is running");

// ---------- Users (JWT challenge) ----------

// Register a new user and return a token.
app.MapPost("/register", async (ToDoDbContext db, LoginRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        return Results.BadRequest("Username and password are required");

    if (await db.Users.AnyAsync(u => u.Username == request.Username))
        return Results.Conflict("This username is already taken");

    var user = new User { Username = request.Username.Trim() };
    user.Password = passwordHasher.HashPassword(user, request.Password);

    db.Users.Add(user);
    await db.SaveChangesAsync();

    return Results.Ok(new { token = CreateToken(user), username = user.Username });
});

// Log in an existing user and return a token.
app.MapPost("/login", async (ToDoDbContext db, LoginRequest request) =>
{
    var user = await db.Users.FirstOrDefaultAsync(u => u.Username == request.Username);
    if (user is null)
        return Results.Unauthorized();

    var check = passwordHasher.VerifyHashedPassword(user, user.Password, request.Password);
    if (check == PasswordVerificationResult.Failed)
        return Results.Unauthorized();

    return Results.Ok(new { token = CreateToken(user), username = user.Username });
});

// ---------- Items (require a valid token) ----------

// Get all the tasks
app.MapGet("/items", async (ToDoDbContext db) =>
    await db.Items.ToListAsync())
    .RequireAuthorization();

// Add a new task
app.MapPost("/items", async (ToDoDbContext db, Item item) =>
{
    db.Items.Add(item);
    await db.SaveChangesAsync();
    return Results.Created($"/items/{item.Id}", item);
}).RequireAuthorization();

// Update a task
app.MapPut("/items/{id}", async (ToDoDbContext db, int id, Item input) =>
{
    var item = await db.Items.FindAsync(id);
    if (item is null) return Results.NotFound();

    if (input.Name is not null) item.Name = input.Name;
    item.IsComplete = input.IsComplete;

    await db.SaveChangesAsync();
    return Results.Ok(item);
}).RequireAuthorization();

// Delete a task
app.MapDelete("/items/{id}", async (ToDoDbContext db, int id) =>
{
    var item = await db.Items.FindAsync(id);
    if (item is null) return Results.NotFound();

    db.Items.Remove(item);
    await db.SaveChangesAsync();
    return Results.NoContent();
}).RequireAuthorization();

app.Run();

record LoginRequest(string Username, string Password);
