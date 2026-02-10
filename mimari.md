# MCP Server Mimarisi — Sifirdan Anlatim

Bu dokuman, **db-explorer** MCP Server'inin nasil insa edildigini, hangi kutuphanelerin neden kullanildigini, baglantinin ne zaman ayakta oldugunu ve tum bilesenler arasindaki iliskiyi adim adim anlatir.

---

## Icerik

1. [Buyuk Resim: Kim Nedir?](#1-buyuk-resim-kim-nedir)
2. [Kullanilan Kutuphaneler](#2-kullanilan-kutuphaneler)
3. [Program.cs — Satir Satir](#3-programcs--satir-satir)
4. [DatabaseTools.cs — MCP Araclari](#4-databasetoolscs--mcp-araclari)
5. [EF Core + Zoo Veri Modeli](#5-ef-core--zoo-veri-modeli)
6. [MCP Baglantisi Ne Zaman Ayakta?](#6-mcp-baglantisi-ne-zaman-ayakta)
7. [Docker vs MCP Server — Roller](#7-docker-vs-mcp-server--roller)
8. [Veri Akis Semasi](#8-veri-akis-semasi)
9. [Komut Referansi](#9-komut-referansi)

---

## 1. Buyuk Resim: Kim Nedir?

Bu projede **uc aktor** var:

```
┌──────────────────────┐
│  MCP CLIENT          │   Claude Desktop, MCP Inspector, VS Code
│  (Araclari kullanan) │   veya herhangi bir MCP uyumlu uygulama
└──────────┬───────────┘
           │  JSON-RPC 2.0 (stdin/stdout)
           │
┌──────────▼───────────┐
│  MCP SERVER          │   Bu proje! (DbExplorerMcp)
│  (Araclari sunan)    │   dotnet run ile baslatilir
│                      │   3 arac sunar: list_tables, describe_table, read_query
└──────────┬───────────┘
           │  TCP (Npgsql)
           │
┌──────────▼───────────┐
│  POSTGRESQL          │   Docker container icinde calisir
│  (Veriyi saklayan)   │   Port 5433'te dinler
│                      │   Zoo temasindaki tum tablolar burada
└──────────────────────┘
```

**Onemli:** MCP Server bir **alt surec** (subprocess) olarak calisir. Client onu `dotnet run` komutuyla baslatir ve stdin/stdout uzerinden iletisim kurar. Server kendi basina bir web sunucusu veya API degildir — sadece stdin'den JSON okur, stdout'a JSON yazar.

---

## 2. Kullanilan Kutuphaneler

Proje dosyasi: `DbExplorerMcp/DbExplorerMcp.csproj`

| Paket | Surum | Ne Ise Yarar |
|-------|-------|-------------|
| **ModelContextProtocol** | 0.8.0-preview.1 | MCP SDK'si. Server olusturma, Stdio transport, `[McpServerTool]` attribute'lari, arac otomatik kesfetme. Tum MCP altyapisinin temelini olusturur. |
| **Microsoft.Extensions.Hosting** | 10.0.2 | .NET Generic Host. DI (Dependency Injection), loglama, yasam dongusu yonetimi. Uygulamanin iskeletini kurar. |
| **Npgsql** | 10.0.1 | PostgreSQL ADO.NET saglayicisi. Ham SQL sorgulari calistirmak icin. `NpgsqlDataSource` baglanti havuzu yoneticisi bu paketten gelir. |
| **Npgsql.EntityFrameworkCore.PostgreSQL** | 10.0.0 | EF Core'un PostgreSQL saglayicisi. Migration ve seed islemleri icin kullanilir. |
| **Microsoft.EntityFrameworkCore.Design** | 10.0.2 | `dotnet ef migrations add` gibi CLI komutlarini calistirmak icin gerekli. Sadece gelistirme zamaninda kullanilir (PrivateAssets=all). |

### Neden Hem Npgsql Hem EF Core?

**Ikisi farkli amaclar icin kullaniliyor:**

- **Npgsql (NpgsqlDataSource)** → MCP araclari icin. `list_tables`, `describe_table`, `read_query` ham SQL calistirir. Hizli, hafif, dogrudan kontrol.
- **EF Core (ZooDbContext)** → Veritabani sema yonetimi icin. Migration olusturma, seed data ekleme. MCP araclari EF Core kullanmaz.

---

## 3. Program.cs — Satir Satir

Program.cs **iki modda** calisir: CLI modu ve MCP Server modu.

### 3.1 Connection String

```csharp
var connectionString = Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")
    ?? "Host=localhost;Port=5433;Database=mcpdb;Username=mcpuser;Password=mcppassword";
```

- Oncelikle `DB_CONNECTION_STRING` ortam degiskenine bakar
- Yoksa varsayilan degeri kullanir (Docker container'a baglanir)
- Port **5433** cunku yerel PostgreSQL 5432'yi kullaniyor

### 3.2 CLI Modu (--migrate, --seed)

```csharp
if (args.Contains("--migrate") || args.Contains("--seed"))
{
    var services = new ServiceCollection();
    services.AddDbContext<ZooDbContext>(opt => opt.UseNpgsql(connectionString));
    await using var sp = services.BuildServiceProvider();
    var db = sp.GetRequiredService<ZooDbContext>();

    if (args.Contains("--migrate"))
    {
        await db.Database.MigrateAsync();     // EF Core migration'lari uygular
    }

    if (args.Contains("--seed"))
    {
        await db.Database.MigrateAsync();     // seed oncesi migration garanti
        await ZooSeeder.SeedAsync(db);        // ornek hayvanat bahcesi verisini ekler
    }

    return;  // <-- CLI isini bitirince cikar, MCP Server BASLAMAZ
}
```

**Bu mod ne yapar?**
- `dotnet run --project DbExplorerMcp -- --migrate` → Tablo yapisini olusturur/gunceller
- `dotnet run --project DbExplorerMcp -- --seed` → Ornek veriyi (10 hayvan, 5 alan, 4 bakici...) ekler
- `return;` ile biter — MCP Server'i baslatmaz

**Neden ayri bir ServiceCollection?**
- CLI modunda Generic Host'a ihtiyac yok
- Sadece EF Core gerekli, minimalist bir DI container yeterli

### 3.3 MCP Server Modu (Normal calisma)

```csharp
var builder = Host.CreateApplicationBuilder(args);
```

.NET Generic Host olusturur. Bu host:
- DI container yonetir
- Loglama yapilandirir
- Uygulamanin yasam dongusunu kontrol eder (baslat/durdur)

```csharp
builder.Logging.AddConsole(options =>
{
    options.LogToStandardErrorThreshold = LogLevel.Trace;
});
```

**KRITIK SATIR.** Tum log ciktisini **stderr**'e yonlendirir. Neden?
- **stdout** = JSON-RPC kanali. MCP Client ile Server arasindaki tum mesajlar buradan akar.
- Eger loglama stdout'a yazarsa, Client gelen JSON'u parse edemez ve baglanti kopar.
- `LogLevel.Trace` = en dusuk seviye, yani **her** log mesaji stderr'e gider.

```csharp
builder.Services
    .AddMcpServer(options =>
    {
        options.ServerInfo = new()
        {
            Name = "db-explorer",
            Version = "1.0.0"
        };
    })
    .WithStdioServerTransport()
    .WithToolsFromAssembly();
```

Uc zincirleme cagri:

| Metot | Ne Yapar |
|-------|----------|
| `AddMcpServer()` | MCP Server servislerini DI'ya kaydeder. `Name` ve `Version` initialize yanıtında Client'a gonderilir. |
| `WithStdioServerTransport()` | Transport olarak stdin/stdout'u kullanir. Server, stdin'den JSON-RPC istegi okur, stdout'a JSON-RPC yaniti yazar. |
| `WithToolsFromAssembly()` | Mevcut assembly'deki (derlenmiş DLL) `[McpServerToolType]` ile isaretli tum siniflari tarar ve icindeki `[McpServerTool]` metotlarini arac olarak kaydeder. |

```csharp
builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));
```

**NpgsqlDataSource** — Npgsql'in baglanti havuzu (connection pool) yoneticisi.
- `Singleton` = uygulama boyunca tek bir ornek
- Thread-safe: birden fazla arac ayni anda kullanabilir
- MCP arac metotlarinda parametre olarak istenir (`NpgsqlDataSource db`) → DI otomatik enjekte eder

```csharp
builder.Services.AddDbContext<ZooDbContext>(opt => opt.UseNpgsql(connectionString));
```

EF Core DbContext'ini kaydeder. MCP araclari bunu kullanmaz ama ileride migration araci eklenirse hazir olur.

```csharp
await builder.Build().RunAsync();
```

Uygulamayi baslatir ve **sonsuza kadar** calisir (ta ki Client baglantisi kesene veya Ctrl+C basilana kadar).

---

## 4. DatabaseTools.cs — MCP Araclari

Dosya: `DbExplorerMcp/Tools/DatabaseTools.cs`

### Sinif Yapisi

```csharp
[McpServerToolType]                    // ← Bu sinifta MCP araclari var
public static class DatabaseTools      // ← static sinif, DI ile NpgsqlDataSource alir
{
    ...
}
```

`[McpServerToolType]` → `WithToolsFromAssembly()` bu attribute'u arar. Buldugu siniflarin icindeki `[McpServerTool]` metotlarini MCP araci olarak sunar.

### Arac 1: list_tables

```csharp
[McpServerTool(Name = "list_tables")]
[Description("Lists all user tables in the public schema of the PostgreSQL database.")]
public static async Task<string> ListTables(NpgsqlDataSource db)
```

- **Parametre:** Yok (Client'in gondermesi gereken bir sey yok)
- **NpgsqlDataSource db:** DI'dan gelir. Client bunu gormez, SDK otomatik ayirir.
- **SQL:** `information_schema.tables` sorgular, `public` semasindaski tum tablolari listeler
- **Cikti:** Tablo isimlerini metin olarak dondurur

### Arac 2: describe_table

```csharp
[McpServerTool(Name = "describe_table")]
[Description("Describes the schema of a specific table...")]
public static async Task<string> DescribeTable(
    NpgsqlDataSource db,
    [Description("The name of the table to describe")] string table_name)
```

- **Parametre:** `table_name` (Client/LLM bunu doldurur)
- **SQL:** `information_schema.columns` — parameterized query (`@tableName`) ile SQL injection'a karsi koruma
- **Cikti:** Kolon adi, veri tipi, nullable, varsayilan deger tablosu

### Arac 3: read_query

```csharp
[McpServerTool(Name = "read_query")]
[Description("Executes a read-only SQL query...")]
public static async Task<string> ReadQuery(
    NpgsqlDataSource db,
    [Description("The SQL SELECT query to execute...")] string query)
```

- **Parametre:** `query` (serbest SQL)
- **Guvenlik kontrolu:**
  1. `INSERT`, `UPDATE`, `DELETE`, `DROP` vb. ile baslayan sorgulari reddeder
  2. Sadece `SELECT`, `WITH`, `EXPLAIN` ile baslayan sorgulari kabul eder
- **Cikti:** Sorgu sonucunu formatli tablo olarak dondurur
- **Not:** Bu client-side bir koruma. Gercek guvenlik icin PostgreSQL tarafinda read-only kullanici olusturulabilir.

### DI Parametresi vs Arac Parametresi — SDK Nasil Ayirir?

MCP SDK, metot imzasindaki her parametreye bakar:

| Parametre | DI'da kayitli mi? | Sonuc |
|-----------|-------------------|-------|
| `NpgsqlDataSource db` | Evet (`AddSingleton` ile) | DI'dan enjekte edilir, Client'a gosterilmez |
| `string table_name` | Hayir | Arac parametresi olarak JSON schema'ya eklenir |
| `string query` | Hayir | Arac parametresi olarak JSON schema'ya eklenir |

Bu mekanizma sayesinde ayni metot imzasinda hem DI servisleri hem kullanici girdileri bulunabilir.

---

## 5. EF Core + Zoo Veri Modeli

### Entity Iliski Haritasi

```
                    Zoo
                     │
                     │ One-to-Many
                     ▼
    ┌────────────────────────────────────┐
    │            Enclosure               │
    │  (Savana, Tropik, Col, Kutup, Akv) │
    └────────────────┬───────────────────┘
                     │ One-to-Many
                     ▼
    ┌────────────────────────────────────┐
    │      Animal (abstract — TPH)       │
    │  ┌──────────┬─────────┬──────────┐ │
    │  │ Mammal   │  Bird   │ Reptile  │ │
    │  │ FurType  │Wingspan │IsVenomous│ │
    │  │IsNocturn │CanFly   │ScaleType │ │
    │  └──────────┴─────────┴──────────┘ │
    └────┬──────────────────────┬────────┘
         │ One-to-One           │ Many-to-Many
         ▼                      ▼
    MedicalRecord            Keeper
    (BloodType,              (FullName,
     LastCheckup,             Specialization,
     Notes)                   HireDate)
```

### Iliski Turleri Aciklama

**1. One-to-Many: Zoo → Enclosure → Animal**
```
Zoo(1) ──── Enclosure(N) ──── Animal(N)
```
- Bir hayvanat bahcesinde birden fazla alan var
- Bir alanda birden fazla hayvan var
- FK: `Enclosure.ZooId`, `Animal.EnclosureId`

**2. TPH Inheritance: Animal → Mammal / Bird / Reptile**
```
Animals tablosu (tek tablo):
┌────┬──────┬──────────┬──────────┬───────────┬──────────┬─────────┐
│ Id │ Name │AnimalType│ FurType  │WingspanCm │IsVenomous│ ...     │
├────┼──────┼──────────┼──────────┼───────────┼──────────┼─────────┤
│ 1  │Simba │ Mammal   │ Short    │   NULL    │  NULL    │ ...     │
│ 5  │Ruzgar│ Bird     │ NULL     │   220     │  NULL    │ ...     │
│ 8  │Croc  │ Reptile  │ NULL     │   NULL    │  false   │ ...     │
└────┴──────┴──────────┴──────────┴───────────┴──────────┴─────────┘
```
- **TPH = Table Per Hierarchy** — tum alt siniflar **tek** tabloda saklanir
- `AnimalType` kolonu (discriminator) hangi sinifa ait oldugunu belirler
- Alt sinifa ait olmayan kolonlar NULL olur (Mammal'in WingspanCm'i yok → NULL)

**3. One-to-One: Animal ↔ MedicalRecord**
```
Animals(1) ──── MedicalRecords(1)
```
- Her hayvanin **en fazla bir** saglik kaydi var
- `MedicalRecord.AnimalId` FK + **UNIQUE INDEX** ile zorlanir
- DbContext'te: `.HasOne().WithOne().HasForeignKey<MedicalRecord>(m => m.AnimalId)`

**4. Many-to-Many: Animal ↔ Keeper**
```
Animals(N) ──── AnimalKeeper (join table) ──── Keepers(N)
```
- Bir hayvanin birden fazla bakicisi olabilir
- Bir bakici birden fazla hayvana bakabilir
- EF Core **otomatik** join tablosu olusturur (`AnimalKeeper`)
- DbContext'te: `.HasMany(a => a.Keepers).WithMany(k => k.Animals)`

### ZooDbContext Onemli Yapilandirmalar

```csharp
// Enum'u veritabaninda string olarak sakla ("Savanna", "Tropical" vb.)
modelBuilder.Entity<Enclosure>()
    .Property(e => e.Biome)
    .HasConversion<string>();
```

Varsayilan davranista enum integer olarak saklanir (0, 1, 2...). `.HasConversion<string>()` ile okunabilir string olarak saklanir.

---

## 6. MCP Baglantisi Ne Zaman Ayakta?

Bu en kritik soru. Kisa cevap:

> **MCP baglantisi, `dotnet run` ile server calisirken VE bir Client ona baglandiginda ayaktadir.**

### Detayli Yasam Dongusu

```
Zaman ──────────────────────────────────────────────────────────►

Docker container:  ═══════════════════════════════════════════════
(PostgreSQL)       ↑ docker compose up -d          Her zaman ayakta
                   Port 5433'te dinliyor

MCP Server:                    ╔═══════════════════════╗
(dotnet run)                   ║  Calisiyor            ║
                               ║  stdin'den bekliyor   ║
                               ╚═══════════════════════╝
                               ↑                       ↑
                          Client baslatir         Client kapatir
                          (veya sen terminalde    (veya Ctrl+C)
                           dotnet run dersin)

MCP Baglantisi:                ╔═══════════════════════╗
(JSON-RPC)                     ║  initialize           ║
                               ║  tools/list           ║
                               ║  tools/call x N       ║
                               ╚═══════════════════════╝
```

### Senaryo 1: Claude Desktop Kullaniminda

```
1. Claude Desktop baslatilir
2. claude_desktop_config.json'daki "command" calistirilir:
   → dotnet run --project .../DbExplorerMcp.csproj
3. Server alt surec olarak baslar, stdin/stdout hazir
4. Claude Desktop → initialize istegi gonderir
5. Server → yeteneklerini bildirir
6. Kullanici Claude'a soru sorar: "Veritabanindaki tablolari listele"
7. Claude → tools/call { name: "list_tables" }
8. Server → PostgreSQL'e SQL gonderir → sonucu dondurur
9. ... (konusma devam ettikce daha fazla tools/call)
10. Claude Desktop kapatilir → Server sureci sonlandirilir
```

**Server, Claude Desktop actikca ayakta kalir.** Kapatinca olur.

### Senaryo 2: MCP Inspector ile Test

```
1. Terminal: npx @modelcontextprotocol/inspector dotnet run --project DbExplorerMcp
2. Inspector, dotnet run'i alt surec olarak baslatir
3. Tarayicide web arayuzu acilir (localhost:6274)
4. Araclari gorup tek tek cagirabilirsin
5. Tarayici sekmesini veya terminali kapatirsan → Server durur
```

### Senaryo 3: Sadece Terminal

```
1. Terminal: dotnet run --project DbExplorerMcp
2. Server baslar ve stdin'den JSON bekler
3. Sen elle JSON yazmadikca bir sey olmaz
4. Ctrl+C ile durdurursun
```

Bu mod normalde kullanilmaz — MCP Server interaktif degildir, bir Client tarafindan tuketilmek icin tasarlanmistir.

### ONEMLI: Docker vs Server Bagimsizligi

| Durum | Docker Container | MCP Server | Sonuc |
|-------|-----------------|------------|-------|
| Docker acik, Server kapali | PostgreSQL calisiyor | - | Veri orada ama kimse sorgulayamaz |
| Docker kapali, Server acik | - | Calisiyor ama DB'ye baglanamaz | Arac cagrilari hata dondurur |
| Ikisi de acik | PostgreSQL calisiyor | Client bekliyor | Tam calisan sistem |
| Ikisi de kapali | - | - | Hic bir sey calismaz |

**Docker container'in acik olmasi, MCP baglantisindan bagimsizdir.** Docker sadece PostgreSQL'i calistirir. MCP baglantisi ise Server uygulamasinin (dotnet run) calismasiyla ilgilidir.

---

## 7. Docker vs MCP Server — Roller

```
┌─────────────────────────────────────────────────────────┐
│ Senin Makinende                                         │
│                                                         │
│  ┌─────────────────┐     ┌──────────────────────────┐   │
│  │ Docker Desktop  │     │ .NET Runtime             │   │
│  │                 │     │                          │   │
│  │  ┌───────────┐  │     │  ┌────────────────────┐  │   │
│  │  │PostgreSQL │  │     │  │ DbExplorerMcp.exe  │  │   │
│  │  │Port 5433  │◄─┼─TCP─┼──│ (MCP Server)       │  │   │
│  │  │           │  │     │  │                    │  │   │
│  │  │ Zoo DB    │  │     │  │ stdin ◄── Client   │  │   │
│  │  │ 12 tablo  │  │     │  │ stdout ──► Client  │  │   │
│  │  └───────────┘  │     │  └────────────────────┘  │   │
│  └─────────────────┘     └──────────────────────────┘   │
│                                                         │
│  Docker'in isi:            MCP Server'in isi:           │
│  - PostgreSQL'i calistir   - Client'tan istek al        │
│  - Veriyi sakla            - SQL calistir               │
│  - Port 5433'te dinle      - Sonucu JSON-RPC ile dondur │
│  - Restart policy          - Arac tanimlarini sun       │
└─────────────────────────────────────────────────────────┘
```

---

## 8. Veri Akis Semasi

Bir kullanicinin "Veritabanindaki tum hayvanlari listele" dedigi an ne olur:

```
Kullanici                    Claude (Client)              MCP Server                PostgreSQL
   │                              │                           │                        │
   │ "Hayvanlari listele"         │                           │                        │
   │─────────────────────────────►│                           │                        │
   │                              │                           │                        │
   │                              │  tools/call               │                        │
   │                              │  { name: "read_query",    │                        │
   │                              │    query: "SELECT         │                        │
   │                              │    Name, Species           │                        │
   │                              │    FROM \"Animals\"" }     │                        │
   │                              │──────────────────────────►│                        │
   │                              │                           │                        │
   │                              │                           │  SQL sorgusu            │
   │                              │                           │───────────────────────►│
   │                              │                           │                        │
   │                              │                           │  10 satir sonuc        │
   │                              │                           │◄───────────────────────│
   │                              │                           │                        │
   │                              │  tools/call result        │                        │
   │                              │  "Simba  Panthera leo     │                        │
   │                              │   Dumbo  Loxodonta...     │                        │
   │                              │   ..."                    │                        │
   │                              │◄──────────────────────────│                        │
   │                              │                           │                        │
   │  "Veritabaninda 10 hayvan   │                           │                        │
   │   var: Simba (aslan),..."   │                           │                        │
   │◄─────────────────────────────│                           │                        │
```

Dikkat: Claude (Client) **hangi SQL'i calistiracagini kendi karar verir**. MCP Server sadece araci sunar ve calistirir. LLM, arac aciklamalarini (`[Description]`) okuyarak hangi araci ne parametrelerle cagirmasi gerektigine karar verir.

---

## 9. Komut Referansi

### Altyapi Komutlari

```bash
# PostgreSQL container'ini baslat
docker compose up -d

# Container durumunu kontrol et
docker ps

# Container'i durdur (veri korunur)
docker compose down

# Container'i durdur VE veriyi sil (sifirdan baslamak icin)
docker compose down -v && docker compose up -d
```

### Proje Komutlari

```bash
# Derle
dotnet build McpPgProject.slnx

# Migration olustur (sema degisikligi sonrasi)
dotnet ef migrations add MigrationAdi --project DbExplorerMcp

# Migration uygula
dotnet run --project DbExplorerMcp -- --migrate

# Seed data ekle (1 Zoo, 5 Enclosure, 10 Animal, 4 Keeper, 10 MedicalRecord)
dotnet run --project DbExplorerMcp -- --seed

# MCP Server'i baslat (stdin/stdout — Client tarafindan kullanilmak icin)
dotnet run --project DbExplorerMcp
```

### Test ve Debug

```bash
# MCP Inspector ile gorsel test (tarayici acilir)
npx @modelcontextprotocol/inspector dotnet run --project DbExplorerMcp

# Dogrudan PostgreSQL'e baglan (Docker icinden)
docker exec -it mcp-postgres psql -U mcpuser -d mcpdb

# Tum tablolari gor (psql icinde)
\dt

# Hayvanlari listele (psql icinde)
SELECT "Name", "Species", "AnimalType" FROM "Animals";
```

### Claude Desktop Yapilandirmasi

Dosya: `%APPDATA%\Claude\claude_desktop_config.json`

```json
{
  "mcpServers": {
    "db-explorer": {
      "command": "dotnet",
      "args": [
        "run",
        "--project",
        "c:\\Users\\DD\\Desktop\\mcp-claude-antigrav\\FirstMcp\\DbExplorerMcp\\DbExplorerMcp.csproj"
      ]
    }
  }
}
```

Bu yapilandirmayla Claude Desktop her acildiginda MCP Server'i otomatik baslatir ve konusma sirasinda veritabanini sorgulayabilir.

---

## Ozet Tablo

| Soru | Cevap |
|------|-------|
| MCP Server ne zaman calisir? | `dotnet run` ile baslatildiginda (veya Client onu baslattiginda) |
| Docker ne zaman gerekli? | MCP Server PostgreSQL'e baglanacaksa her zaman acik olmali |
| stdout'a yazabilir miyim? | **HAYIR.** stdout = JSON-RPC. Tum log → stderr. |
| Yeni arac nasil eklenir? | `DatabaseTools.cs`'ye `[McpServerTool]` metot ekle, derle, calistir |
| Veriyi sifirlamak istiyorum | `docker compose down -v && docker compose up -d` sonra `--migrate --seed` |
| Client kimdir? | Claude Desktop, MCP Inspector, VS Code veya herhangi bir MCP uyumlu uygulama |
| Server kimdir? | Bu proje — DbExplorerMcp |
