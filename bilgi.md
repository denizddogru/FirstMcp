# MCP Nedir ve Bu Projede Nasil Kullanilir?

## MCP (Model Context Protocol) Nedir?

MCP, yapay zeka modelleri (Claude, GPT vs.) ile dis dunya arasinda kopru kuran acik bir protokoldur. Anthropic tarafindan gelistirilmistir.

Temel fikir basit: **LLM'ler tek baslarina dosya okuyamaz, veritabani sorgulayamaz, API cagrilamaz.** MCP bu sinirlamayi ortadan kaldirir. LLM'e "arac" (tool) tanimlayarak dis sistemlerle etkilesim kurmasini saglar.

### Analoji: USB gibi dusun

USB oncesi her cihazin farkli bir baglanti portu vardi. USB hepsini tek bir standarda birlestirdi. MCP de ayni seyi AI araclari icin yapiyor:

```
Eskiden:  Claude <-> ozel kod <-> PostgreSQL
          Claude <-> baska ozel kod <-> dosya sistemi
          Claude <-> daha baska kod <-> API

MCP ile:  Claude <-> MCP Protokolu <-> herhangi bir MCP Server
```

### Temel Bilesenler

```
┌─────────────┐     JSON-RPC (stdio)     ┌─────────────────┐
│  MCP Client │ ◄═══════════════════════► │   MCP Server    │
│  (Claude,   │    initialize             │  (bu proje!)    │
│   Inspector)│    tools/list             │                 │
│             │    tools/call             │  ┌───────────┐  │
│             │                           │  │list_tables│  │
│             │                           │  │describe   │  │
│             │                           │  │read_query │  │
│             │                           │  └───────────┘  │
└─────────────┘                           └────────┬────────┘
                                                   │
                                                   │ Npgsql
                                                   ▼
                                          ┌─────────────────┐
                                          │   PostgreSQL     │
                                          │   (Docker)       │
                                          └─────────────────┘
```

**MCP Client** = Araclari kullanan taraf (Claude Desktop, MCP Inspector, VS Code)
**MCP Server** = Araclari sunan taraf (**bu proje**)
**Transport** = Ikisi arasindaki iletisim kanali (bu projede Stdio — yani stdin/stdout)
**Tools** = Server'in sundugu yetenekler (list_tables, describe_table, read_query)

---

## MCP Yasam Dongusu (Lifecycle)

Bir MCP oturumu su adimlarda ilerler:

```
1. Client, Server'i alt surec olarak baslatir (dotnet run)
2. Client → Server: "initialize" istegi (yeteneklerini sor)
3. Server → Client: "Ben db-explorer v1.0.0, su araclari sunuyorum..."
4. Client → Server: "tools/list" (mevcut araclari listele)
5. Server → Client: [list_tables, describe_table, read_query] + JSON semalari
6. Client → Server: "tools/call" { name: "list_tables" }
7. Server → Client: "products, users, orders..."
8. ... (daha fazla tools/call)
9. Client baglantisi keser → Server kapanir
```

Tum iletisim **JSON-RPC 2.0** formatinda, **stdout** uzerinden gerceklesir. Bu yuzden server kodunda **asla** `Console.WriteLine` kullanilmaz — stdout'a yazilan her sey protokolu bozar.

---

## Bu Projede Ne Yapman Gerekiyor?

### Onkosu: Docker'da PostgreSQL Baslatma

```bash
cd c:\Users\DD\Desktop\mcp-claude-antigrav\FirstMcp
docker compose up -d
```

Bu komut:
- PostgreSQL 16 container'ini baslatir (port 5432)
- `init.sql` dosyasini otomatik calistirir (products tablosu + ornek veriler olusur)
- Container adi: `mcp-postgres`

Dogrulama:
```bash
docker exec -it mcp-postgres psql -U mcpuser -d mcpdb -c "SELECT * FROM products;"
```

### Adim 1: Projeyi Derleme

```bash
dotnet build McpPgProject.slnx
```

### Adim 2: MCP Inspector ile Test Etme (Onerilen)

```bash
npx @modelcontextprotocol/inspector dotnet run --project DbExplorerMcp
```

Bu komut bir web arayuzu acar. Orada:
- Server'in baglandigini gorursun
- 3 araci (list_tables, describe_table, read_query) listeleyebilirsin
- Her araci tek tek cagirip sonuclari gorebilirsin

### Adim 3: Claude Desktop'a Baglama

`%APPDATA%\Claude\claude_desktop_config.json` dosyasina ekle:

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

Claude Desktop'u yeniden baslat. Artik Claude, konusma sirasinda veritabanini sorgulayabilir.

---

## Proje Yapisi ve Kod Rehberi

### Program.cs — Giris Noktasi

```
Host.CreateApplicationBuilder(args)
  → Logging: stderr'e yonlendir (stdout JSON-RPC icin ayrilmis)
  → AddMcpServer: server adi ve surumu tanimla
  → WithStdioServerTransport: stdin/stdout uzerinden iletisim
  → WithToolsFromAssembly: [McpServerToolType] isaretli siniflari otomatik bul
  → NpgsqlDataSource: PostgreSQL baglanti havuzu (singleton)
```

### Tools/DatabaseTools.cs — Arac Tanimlari

Yeni bir MCP araci eklemek icin bu dosyaya metot eklenir:

```csharp
[McpServerTool(Name = "arac_adi")]
[Description("Aracin ne yaptiginin aciklamasi — LLM bunu okur")]
public static async Task<string> AracAdi(
    NpgsqlDataSource db,                                    // DI'dan gelir, arac parametresi DEGIL
    [Description("Parametre aciklamasi")] string parametre) // Bu arac parametresi OLUR
{
    // SQL calistir, sonucu string olarak dondur
}
```

**Onemli kurallar:**
- `NpgsqlDataSource db` → DI container'dan enjekte edilir, kullaniciya gosterilmez
- `string parametre` → JSON sema olarak client'a sunulur, LLM bunu doldurur
- `[Description]` → LLM'in araci dogru kullanmasi icin kritik
- Donus tipi `string` → sonuc metin olarak client'a iletilir

### Yeni Arac Ekleme Ornegi

Diyelim "tablo sayisini goster" araci eklemek istiyorsun:

```csharp
[McpServerTool(Name = "count_rows")]
[Description("Returns the total number of rows in a given table.")]
public static async Task<string> CountRows(
    NpgsqlDataSource db,
    [Description("The table name to count rows in")] string table_name)
{
    // Parameterized query kullan — SQL injection'a karsi
    var sql = "SELECT COUNT(*) FROM " + ... // YANLIS!
    var sql = "SELECT COUNT(*) FROM information_schema..."; // Guvenli yol
}
```

---

## Sik Karsilasilan Sorunlar

### "Server baglaniyor ama hemen kapaniyor"
- PostgreSQL calisiyor mu? `docker ps` ile kontrol et
- Connection string dogru mu? Varsayilan: `Host=localhost;Port=5432;Database=mcpdb;Username=mcpuser;Password=mcppassword`
- `DB_CONNECTION_STRING` ortam degiskeni ile degistirilebilir

### "Araclar gorunmuyor"
- Sinif `[McpServerToolType]` ile isaretli mi?
- Metot `[McpServerTool]` ile isaretli mi?
- `WithToolsFromAssembly()` Program.cs'de var mi?

### "init.sql calismadi, tablo yok"
- `pgdata` volume'u zaten varsa init.sql tekrar calismaz
- Sifirlamak icin: `docker compose down -v && docker compose up -d`

### "JSON-RPC hatasi / baglanti bozuk"
- stdout'a bir sey yazdiran kod var mi? (Console.WriteLine, loglama vs.)
- Tum log ciktisi stderr'e gitmeli — Program.cs'deki `LogToStandardErrorThreshold` ayarini kontrol et

---

## Kavram Sozlugu

| Terim | Anlami |
|-------|--------|
| **MCP** | Model Context Protocol — AI ile dis sistemler arasi standart iletisim protokolu |
| **MCP Server** | Arac sunan uygulama (bu proje) |
| **MCP Client** | Araclari kullanan uygulama (Claude Desktop, Inspector) |
| **Stdio Transport** | stdin/stdout uzerinden JSON-RPC iletisimi |
| **Tool** | Server'in sundugu tek bir yetenek (orn: list_tables) |
| **JSON-RPC 2.0** | Istek/yanit formatı — MCP'nin iletisim dili |
| **NpgsqlDataSource** | Npgsql'in baglanti havuzu yoneticisi — thread-safe, singleton |
| **DI (Dependency Injection)** | .NET'in bagimlilik enjeksiyon sistemi — NpgsqlDataSource bu yolla araclara ulasir |
