using System.Globalization;
using Core;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;
using Core.Events;
using Core.Import;
using Core.Notifications;
using Core.Reports;
using Core.Services;
using Core.Storage;

internal static class Shell
{
    public static int Run(string[] args, string? defaultDataPath = null)
    {
        Console.InputEncoding = System.Text.Encoding.UTF8;

        string logDir = Path.Combine(AppContext.BaseDirectory, "logs");
        Directory.CreateDirectory(logDir);
        string logPath = Path.Combine(logDir, "app.log");
        string skippedPath = Path.Combine(logDir, "import-skipped.log");

        IOrderStore store = OrderStoreFactory.Create(args, defaultDataPath);
        INotificationSink? sink = CreateSink(args, Path.Combine(logDir, "sink.log"));
        var service = new OrderService(store, sink);

        // РџС–РґРїРёСЃРЅРёРє 1: С–РјРµРЅРѕРІР°РЅРёР№ РґРµР»РµРіР°С‚ Сѓ Р·РјС–РЅРЅС–Р№, С‰РѕР± РјРѕР¶РЅР° Р±СѓР»Рѕ РІС–РґРїРёСЃР°С‚РёСЃСЏ (-=)
        EventHandler<OrderChangedEventArgs> logHandler = (_, e) =>
        {
            string line = $"{e.At:HH:mm:ss} {e.Kind,-10} {e.OrderId} СЂСЏРґРєС–РІ={e.LinesCount,2} СЃСѓРјР°={e.Total,10:F2}";
            Console.WriteLine($"  [РїРѕРґС–СЏ] {line}");
            File.AppendAllText(logPath, line + Environment.NewLine);
        };
        bool logging = true;
        service.Changed += logHandler;

        // РџС–РґРїРёСЃРЅРёРє 2: Р»СЏРјР±РґР°-Р»С–С‡РёР»СЊРЅРёРє С–Р· Р·Р°РјРёРєР°РЅРЅСЏРј РЅР°Рґ Р·РјС–РЅРЅРѕСЋ events
        int events = 0;
        var customers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        service.Changed += (_, _) => events++;

        Console.WriteLine("=== CrossApp shell (Р›Р 5-Р›Р 7) ===");
        Console.WriteLine($"РЎС…РѕРІРёС‰Рµ : {store.GetType().Name}");
        Console.WriteLine($"Sink    : {sink?.GetType().Name ?? "РЅРµРјР°С”"}");
        Console.WriteLine($"Р›РѕРі РїРѕРґС–Р№: {logPath}");
        Console.WriteLine("РљРѕРјР°РЅРґР° help РїРѕРєР°Р¶Рµ РІСЃС– РєРѕРјР°РЅРґРё, exit Р·Р°РІРµСЂС€СѓС” СЂРѕР±РѕС‚Сѓ.");

        while (true)
        {
            Console.Write("> ");
            string? input = Console.ReadLine();
            if (input is null)
                break;

            string[] p = Tokenize(input);
            if (p.Length == 0)
                continue;

            try
            {
                if (!Handle(p))
                    break;
            }
            catch (Exception ex)
            {
                // Р’РёРЅСЏС‚РѕРє РґРѕРјРµРЅСѓ: РїРѕРґС–С— РќР• Р±СѓР»Рѕ, Р±Рѕ OnChanged СЃС‚РѕС—С‚СЊ РїС–СЃР»СЏ СѓСЃРїС–С€РЅРѕС— Р·РјС–РЅРё
                Console.WriteLine($"  РџРѕРјРёР»РєР°: {ex.GetType().Name} вЂ” {ex.Message}");
            }
        }

        Console.WriteLine($"РџРѕРґС–Р№ РѕС‚СЂРёРјР°РЅРѕ Р·Р° СЃРµСЃС–СЋ: {events}");
        return 0;

        bool Handle(string[] p)
        {
            switch (p[0].ToLowerInvariant())
            {
                case "help":
                    PrintHelp();
                    PrintReportHelp();
                    return true;

                case "exit":
                case "quit":
                    return false;

                case "list":
                    {
                        var all = service.All();
                        Console.WriteLine($"  РЈСЃСЊРѕРіРѕ: {all.Count}");
                        foreach (Order o in all)
                            Console.WriteLine($"  {o}");
                        return true;
                    }

                case "get":
                    {
                        if (p.Length < 2) { Console.WriteLine("  Р’РёРєРѕСЂРёСЃС‚Р°РЅРЅСЏ: get <id>"); return true; }
                        Order? found = service.Find(p[1]);
                        Console.WriteLine(found is null ? $"  Р—Р°РјРѕРІР»РµРЅРЅСЏ {p[1]} РЅРµ Р·РЅР°Р№РґРµРЅРѕ." : $"  {found}");
                        return true;
                    }

                case "add":
                    {
                        if (p.Length < 2) { Console.WriteLine("  Р’РёРєРѕСЂРёСЃС‚Р°РЅРЅСЏ: add <customerId>"); return true; }
                        Order created = service.CreateOrder(p[1]);
                        Console.WriteLine($"  РЎС‚РІРѕСЂРµРЅРѕ: {created}");
                        return true;
                    }

                case "line":
                    {
                        if (p.Length < 6) { Console.WriteLine("  Р’РёРєРѕСЂРёСЃС‚Р°РЅРЅСЏ: line <orderId> <productId> \"РЅР°Р·РІР°\" <С†С–РЅР°> <РєС–Р»СЊРєС–СЃС‚СЊ>"); return true; }
                        if (!decimal.TryParse(p[4].Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal price))
                        { Console.WriteLine($"  Р¦С–РЅР° '{p[4]}' РЅРµ С” С‡РёСЃР»РѕРј."); return true; }
                        if (!int.TryParse(p[5], out int qty))
                        { Console.WriteLine($"  РљС–Р»СЊРєС–СЃС‚СЊ '{p[5]}' РЅРµ С” С†С–Р»РёРј С‡РёСЃР»РѕРј."); return true; }
                        service.AddLine(p[1], p[2], p[3], price, qty);
                        Console.WriteLine($"  РћРЅРѕРІР»РµРЅРѕ: {service.Find(p[1])}");
                        return true;
                    }

                case "confirm":
                    {
                        if (p.Length < 2) { Console.WriteLine("  Р’РёРєРѕСЂРёСЃС‚Р°РЅРЅСЏ: confirm <id>"); return true; }
                        service.Confirm(p[1]);
                        Console.WriteLine($"  РџС–РґС‚РІРµСЂРґР¶РµРЅРѕ: {service.Find(p[1])}");
                        return true;
                    }

                case "cancel":
                    {
                        if (p.Length < 2) { Console.WriteLine("  Р’РёРєРѕСЂРёСЃС‚Р°РЅРЅСЏ: cancel <id>"); return true; }
                        service.Cancel(p[1]);
                        Console.WriteLine($"  РЎРєР°СЃРѕРІР°РЅРѕ: {service.Find(p[1])}");
                        return true;
                    }

                case "remove":
                    {
                        if (p.Length < 2) { Console.WriteLine("  Р’РёРєРѕСЂРёСЃС‚Р°РЅРЅСЏ: remove <id>"); return true; }
                        Console.WriteLine(service.Remove(p[1]) ? $"  Р’РёРґР°Р»РµРЅРѕ {p[1]}." : $"  Р—Р°РјРѕРІР»РµРЅРЅСЏ {p[1]} РЅРµ Р·РЅР°Р№РґРµРЅРѕ.");
                        return true;
                    }

                case "search":
                    {
                        if (p.Length < 2) { Console.WriteLine("  Р’РёРєРѕСЂРёСЃС‚Р°РЅРЅСЏ: search <confirmed|draft|cancelled|customer|min-total|max-total|min-lines> [Р·РЅР°С‡РµРЅРЅСЏ]"); return true; }
                        string? value = p.Length > 2 ? p[2] : null;
                        Func<Order, bool>? predicate = BuildPredicate(p[1].ToLowerInvariant(), value);
                        if (predicate is null)
                        {
                            Console.WriteLine($"  РќРµРІС–РґРѕРјРёР№ Р°Р±Рѕ РЅРµРєРѕСЂРµРєС‚РЅРёР№ РєСЂРёС‚РµСЂС–Р№: '{p[1]}' Р·С– Р·РЅР°С‡РµРЅРЅСЏРј '{value}'.");
                            return true;
                        }
                        IReadOnlyList<Order> found = service.Search(predicate);
                        Console.WriteLine($"  Р—РЅР°Р№РґРµРЅРѕ: {found.Count}");
                        foreach (Order o in found)
                            Console.WriteLine($"  {o}");
                        return true;
                    }

                case "log":
                    {
                        string mode = p.Length > 1 ? p[1].ToLowerInvariant() : "";
                        if (mode == "off")
                        {
                            if (logging) { service.Changed -= logHandler; logging = false; }
                            Console.WriteLine("  Р›РѕРіРµСЂ РІС–РґРїРёСЃР°РЅРѕ: РєРѕРЅСЃРѕР»СЊ С– С„Р°Р№Р» С‚РµРїРµСЂ РјРѕРІС‡Р°С‚СЊ, Р»С–С‡РёР»СЊРЅРёРє РїСЂР°С†СЋС”.");
                        }
                        else if (mode == "on")
                        {
                            if (!logging) { service.Changed += logHandler; logging = true; }
                            Console.WriteLine("  Р›РѕРіРµСЂ РїС–РґРїРёСЃР°РЅРѕ.");
                        }
                        else
                        {
                            Console.WriteLine($"  Р›РѕРіРµСЂ: {(logging ? "СѓРІС–РјРєРЅРµРЅРѕ" : "РІРёРјРєРЅРµРЅРѕ")}. Р’РёРєРѕСЂРёСЃС‚Р°РЅРЅСЏ: log on | log off");
                        }
                        return true;
                    }

                case "customer":
                    {
                        if (p.Length < 3) { Console.WriteLine("  Р’РёРєРѕСЂРёСЃС‚Р°РЅРЅСЏ: customer <id> \"Р†Рј'СЏ\""); return true; }
                        customers[p[1]] = p[2];
                        Console.WriteLine($"  РљР»С–С”РЅС‚Р° {p[1]} ({p[2]}) Р·Р°СЂРµС”СЃС‚СЂРѕРІР°РЅРѕ РґР»СЏ report join.");
                        return true;
                    }

                case "report":
                    {
                        string kind = p.Length > 1 ? p[1].ToLowerInvariant() : "";
                        IReadOnlyList<Order> source = service.All();

                        switch (kind)
                        {
                            case "top":
                                {
                                    int n = p.Length > 2 && int.TryParse(p[2], out int parsedN) ? parsedN : 5;
                                    Console.WriteLine($"  РўРћРџ-{n} Р·Р°РјРѕРІР»РµРЅСЊ Р·Р° СЃСѓРјРѕСЋ:");
                                    PrintOrderLines(ReportService.TopByTotal(source, n));
                                    return true;
                                }

                            case "ext":
                                {
                                    int n = p.Length > 2 && int.TryParse(p[2], out int parsedN) ? parsedN : 3;
                                    Console.WriteLine($"  РўРћРџ-{n} Р·Р°РјРѕРІР»РµРЅСЊ Р·Р° РєС–Р»СЊРєС–СЃС‚СЋ РїРѕР·РёС†С–Р№ (TopBy):");
                                    PrintOrderLines(ReportService.TopByLines(source, n));
                                    return true;
                                }

                            case "high":
                                {
                                    decimal min = p.Length > 2
                                        && decimal.TryParse(p[2].Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsedMin)
                                        ? parsedMin : 800m;
                                    Console.WriteLine($"  Р—Р°РјРѕРІР»РµРЅРЅСЏ С–Р· СЃСѓРјРѕСЋ >= {min:F2}:");
                                    PrintOrderLines(ReportService.HighValueOrders(source, min));
                                    return true;
                                }

                            case "groups":
                            case "query":
                                {
                                    var groups = kind == "groups"
                                        ? ReportService.ByStatus(source)
                                        : ReportService.ByStatusQuerySyntax(source);
                                    Console.WriteLine(kind == "groups"
                                        ? "  Р РѕР·РїРѕРґС–Р» Р·Р° СЃС‚Р°С‚СѓСЃР°РјРё (method syntax):"
                                        : "  Р РѕР·РїРѕРґС–Р» Р·Р° СЃС‚Р°С‚СѓСЃР°РјРё (query syntax):");
                                    foreach (StatusGroupSummary g in groups)
                                        Console.WriteLine($"  РЎС‚Р°С‚СѓСЃ: {g.Status,-10} РљС–Р»СЊРєС–СЃС‚СЊ: {g.Count,3}  Р—Р°РіР°Р»СЊРЅР° СЃСѓРјР°: {g.TotalAmount,10:F2}");
                                    return true;
                                }

                            case "sum":
                                {
                                    var t = ReportService.Totals(source);
                                    Console.WriteLine($"  РЈСЃСЊРѕРіРѕ Р·Р°РјРѕРІР»РµРЅСЊ : {t.Count}");
                                    Console.WriteLine($"  Р—Р°РіР°Р»СЊРЅР° СЃСѓРјР°    : {t.Total:F2}");
                                    Console.WriteLine($"  РЎРµСЂРµРґРЅС–Р№ С‡РµРє     : {t.Average:F2}");
                                    Console.WriteLine($"  РњР°РєСЃРёРјР°Р»СЊРЅРёР№ С‡РµРє : {t.Max:F2}");
                                    return true;
                                }

                            case "join":
                                {
                                    var customerList = source.Select(o => o.CustomerId).Distinct()
                                        .Select(id => new CustomerDto(id, customers.TryGetValue(id, out var nm) ? nm : "(С–Рј'СЏ РЅРµ РІРєР°Р·Р°РЅРѕ)"))
                                        .Concat(customers
                                            .Where(c => !source.Any(o => o.CustomerId.Equals(c.Key, StringComparison.OrdinalIgnoreCase)))
                                            .Select(c => new CustomerDto(c.Key, c.Value)))
                                        .ToList();
                                    Console.WriteLine("  GroupJoin: РєР»С–С”РЅС‚Рё x Р·Р°РјРѕРІР»РµРЅРЅСЏ (РєР»С–С”РЅС‚ Р±РµР· Р·Р°РјРѕРІР»РµРЅСЊ С‚РµР¶ Р»РёС€Р°С”С‚СЊСЃСЏ):");
                                    foreach (CustomerOrdersSummary s in ReportService.CustomerOrdersReport(customerList, source))
                                        Console.WriteLine($"  {s.CustomerId,-8} {s.CustomerName,-24} Р—Р°РјРѕРІР»РµРЅСЊ: {s.OrdersCount,2}  Р—Р°РіР°Р»РѕРј: {s.TotalAmount,10:F2}");
                                    return true;
                                }

                            case "deferred":
                                {
                                    decimal limit = p.Length > 2
                                        && decimal.TryParse(p[2].Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsedLimit)
                                        ? parsedLimit : 500m;

                                    var list = service.All().ToList();
                                    var query = list.Where(o => o.Total > limit);
                                    Console.WriteLine($"  Р—Р°РїРёС‚ РїРѕР±СѓРґРѕРІР°РЅРѕ, Р°Р»Рµ С‰Рµ РЅРµ РІРёРєРѕРЅР°РЅРѕ. Р”Рѕ Р·РјС–РЅ Count(): {query.Count()}");

                                    Order temp = service.CreateOrder("C-DEFERRED");
                                    service.AddLine(temp.Id, "P-TMP", "РўРёРјС‡Р°СЃРѕРІРёР№ С‚РѕРІР°СЂ", limit + 1, 1);
                                    list.Add(service.Find(temp.Id)!);
                                    Console.WriteLine($"  РџС–СЃР»СЏ РґРѕРґР°РІР°РЅРЅСЏ СЂРµР°Р»СЊРЅРѕРіРѕ Р·Р°РјРѕРІР»РµРЅРЅСЏ {temp.Id} Сѓ РґР¶РµСЂРµР»Рѕ Count(): {query.Count()}");

                                    var snapshot = query.ToList();
                                    list.Clear();
                                    Console.WriteLine($"  РџС–СЃР»СЏ Clear(): Сѓ Р·РЅС–РјРєСѓ (ToList) {snapshot.Count}, Сѓ СЃР°РјРѕРјСѓ Р·Р°РїРёС‚С– Count() {query.Count()}");

                                    service.Remove(temp.Id);
                                    Console.WriteLine($"  РўРёРјС‡Р°СЃРѕРІРµ Р·Р°РјРѕРІР»РµРЅРЅСЏ {temp.Id} РІРёРґР°Р»РµРЅРѕ Р·С– СЃС…РѕРІРёС‰Р°.");
                                    return true;
                                }

                            case "bench":
                                {
                                    int count = p.Length > 2 && int.TryParse(p[2], out int parsedCount) ? parsedCount : 100_000;
                                    var (withToList, withoutToList) = ReportService.RunBenchmark(count);
                                    Console.WriteLine($"  {count} Р·РіРµРЅРµСЂРѕРІР°РЅРёС… Р·Р°РїРёСЃС–РІ:");
                                    Console.WriteLine($"  1) Р— ToList() СѓСЃРµСЂРµРґРёРЅС– Р»Р°РЅС†СЋР¶РєР° : {withToList} ms");
                                    Console.WriteLine($"  2) Р‘Р•Р— ToList() СѓСЃРµСЂРµРґРёРЅС–        : {withoutToList} ms");
                                    return true;
                                }

                            default:
                                PrintReportHelp();
                                return true;
                        }
                    }

                case "seed":
                    {
                        int added = 0;
                        foreach (Order seedOrder in SampleData.Orders())
                        {
                            if (service.Find(seedOrder.Id) is null)
                            {
                                store.Add(seedOrder);
                                added++;
                            }
                        }
                        Console.WriteLine($"  Р”РѕРґР°РЅРѕ СЃС‚Р°СЂС‚РѕРІРёС… Р·Р°РјРѕРІР»РµРЅСЊ: {added}. РЈСЃСЊРѕРіРѕ Сѓ СЃС…РѕРІРёС‰С–: {service.All().Count}.");
                        return true;
                    }

                case "file":
                    {
                        bool fileBacked = args.Contains("--file") || args.Contains("--data");
                        if (!fileBacked)
                        {
                            Console.WriteLine("  РЎС…РѕРІРёС‰Рµ РІ РїР°Рј'СЏС‚С–, С„Р°Р№Р»Сѓ РЅРµРјР°С”. Р—Р°РїСѓСЃС‚С–С‚СЊ Р· --data data\\orders.json");
                            return true;
                        }

                        string storagePath = OrderStoreFactory.ResolveDataPath(args);
                        if (!File.Exists(storagePath))
                        {
                            Console.WriteLine($"  Р¤Р°Р№Р»Сѓ {Path.GetFullPath(storagePath)} С‰Рµ РЅРµРјР°С” (РЅС–С‡РѕРіРѕ РЅРµ Р·Р±РµСЂРµР¶РµРЅРѕ).");
                            return true;
                        }

                        string fileText = File.ReadAllText(storagePath, System.Text.Encoding.UTF8);
                        if (p.Length > 1 && p[1].Equals("raw", StringComparison.OrdinalIgnoreCase))
                        {
                            Console.WriteLine(fileText);
                            return true;
                        }

                        using var fileDoc = System.Text.Json.JsonDocument.Parse(fileText);
                        Console.WriteLine($"  Р¤Р°Р№Р»: {Path.GetFullPath(storagePath)}");
                        Console.WriteLine($"  Р—Р°РїРёСЃС–РІ Сѓ С„Р°Р№Р»С–: {fileDoc.RootElement.GetArrayLength()}");
                        foreach (var el in fileDoc.RootElement.EnumerateArray())
                            Console.WriteLine($"  {el.GetProperty("Id").GetString(),-10} РєР»С–С”РЅС‚ {el.GetProperty("CustomerId").GetString(),-8} {el.GetProperty("Status").GetString(),-10} СЂСЏРґРєС–РІ: {el.GetProperty("Lines").GetArrayLength()}");
                        return true;
                    }

                case "events":
                    Console.WriteLine($"  РџРѕРґС–Р№ РѕС‚СЂРёРјР°РЅРѕ Р»С–С‡РёР»СЊРЅРёРєРѕРј: {events}; Р»РѕРіРµСЂ {(logging ? "СѓРІС–РјРєРЅРµРЅРѕ" : "РІРёРјРєРЅРµРЅРѕ")}.");
                    return true;

                case "import":
                    {
                        string csvPath = p.Length > 1 ? p[1] : Path.Combine("data", "sample.csv");
                        string customer = p.Length > 2 ? p[2] : "C-IMPORT";
                        if (!File.Exists(csvPath))
                        {
                            Console.WriteLine($"  Р¤Р°Р№Р» РЅРµ Р·РЅР°Р№РґРµРЅРѕ: {Path.GetFullPath(csvPath)}");
                            return true;
                        }

                        int skipped = 0;
                        // Action<string>: РЅРµРіР°Р№РЅРёР№ Р·РІС–С‚ РїСЂРѕ РєРѕР¶РµРЅ РїСЂРѕРїСѓС‰РµРЅРёР№ СЂСЏРґРѕРє РїС–Рґ С‡Р°СЃ РїР°СЂСЃРёРЅРіСѓ
                        ImportResult<ProductDto> result = ProductCsvImporter.Load(csvPath, message =>
                        {
                            skipped++;
                            Console.WriteLine($"  [SKIPPED] {message}");
                            File.AppendAllText(skippedPath, $"{DateTimeOffset.Now:HH:mm:ss} {csvPath}: {message}{Environment.NewLine}");
                        });

                        Order order = service.CreateOrder(customer);
                        foreach (ProductDto product in result.Items)
                            service.AddLine(order.Id, product.Id, product.Name, product.Price, 1);

                        Console.WriteLine($"  Р†РјРїРѕСЂС‚РѕРІР°РЅРѕ {result.Items.Count} РїРѕР·РёС†С–Р№ Сѓ Р·Р°РјРѕРІР»РµРЅРЅСЏ {order.Id}, РїСЂРѕРїСѓС‰РµРЅРѕ {skipped}.");
                        Console.WriteLine($"  РџС–РґСЃСѓРјРѕРє: {service.Find(order.Id)}");
                        return true;
                    }

                default:
                    Console.WriteLine($"  РќРµРІС–РґРѕРјР° РєРѕРјР°РЅРґР° '{p[0]}'. Р’РІРµРґС–С‚СЊ help.");
                    return true;
            }
        }
    }

    private static void PrintOrderLines(IReadOnlyList<OrderReportLine> lines)
    {
        if (lines.Count == 0)
        {
            Console.WriteLine("  (РїРѕСЂРѕР¶РЅСЊРѕ)");
            return;
        }

        foreach (OrderReportLine l in lines)
            Console.WriteLine($"  {l.OrderId,-10} РљР»С–С”РЅС‚: {l.CustomerId,-8} Р СЏРґРєС–РІ: {l.LinesCount,2} РЎСѓРјР°: {l.Total,10:F2} [{l.Status}]");
    }

    private static void PrintReportHelp()
    {
        Console.WriteLine("  customer <id> \"Р†Рј'СЏ\"                  - Р·Р°СЂРµС”СЃС‚СЂСѓРІР°С‚Рё РєР»С–С”РЅС‚Р° РґР»СЏ report join");
        Console.WriteLine("  report top [n]                         - С‚РѕРї-n Р·Р°РјРѕРІР»РµРЅСЊ Р·Р° СЃСѓРјРѕСЋ (TopBy)");
        Console.WriteLine("  report ext [n]                         - С‚РѕРї-n Р·Р° РєС–Р»СЊРєС–СЃС‚СЋ РїРѕР·РёС†С–Р№");
        Console.WriteLine("  report high [РјС–РЅ.СЃСѓРјР°]                 - Р·Р°РјРѕРІР»РµРЅРЅСЏ РІС–Рґ СЃСѓРјРё (Where+СЃРѕСЂС‚СѓРІР°РЅРЅСЏ)");
        Console.WriteLine("  report groups | report query           - СЂРѕР·РїРѕРґС–Р» Р·Р° СЃС‚Р°С‚СѓСЃР°РјРё (GroupBy)");
        Console.WriteLine("  report sum                             - РєС–Р»СЊРєС–СЃС‚СЊ, СЃСѓРјР°, СЃРµСЂРµРґРЅС–Р№ С– РјР°РєСЃ. С‡РµРє");
        Console.WriteLine("  report join                            - GroupJoin РєР»С–С”РЅС‚С–РІ С– Р·Р°РјРѕРІР»РµРЅСЊ");
        Console.WriteLine("  report deferred [РїРѕСЂС–Рі]                - РІС–РґРєР»Р°РґРµРЅРµ РІРёРєРѕРЅР°РЅРЅСЏ РЅР° СЂРµР°Р»СЊРЅРёС… РґР°РЅРёС…");
        Console.WriteLine("  report bench [n]                       - Stopwatch: ToList СѓСЃРµСЂРµРґРёРЅС– Р»Р°РЅС†СЋР¶РєР° С‡Рё РЅС–");
    }

    private static INotificationSink? CreateSink(string[] args, string sinkLogPath)
    {
        int i = Array.IndexOf(args, "--sink");
        if (i < 0 || i + 1 >= args.Length)
            return null;

        if (args[i + 1] == "console")
            return new ConsoleSink();
        if (args[i + 1] == "file")
            return new FileSink(sinkLogPath);
        return null;
    }

    private static Func<Order, bool>? BuildPredicate(string type, string? value)
    {
        if (type == "confirmed") return o => o.Status == OrderStatus.Confirmed;
        if (type == "draft") return o => o.Status == OrderStatus.Draft;
        if (type == "cancelled") return o => o.Status == OrderStatus.Cancelled;
        if (type == "customer" && value is not null) return o => o.CustomerId == value;

        if (type == "min-total" && value is not null
            && decimal.TryParse(value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal min))
            return o => o.Total >= min;

        if (type == "max-total" && value is not null
            && decimal.TryParse(value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal max))
            return o => o.Total <= max;

        if (type == "min-lines" && value is not null && int.TryParse(value, out int lines))
            return o => o.Lines.Count >= lines;

        return null;
    }

    // Р РѕР·Р±РёРІР°С” СЂСЏРґРѕРє РЅР° СЃР»РѕРІР°; С‚РµРєСЃС‚ Сѓ Р»Р°РїРєР°С… Р»РёС€Р°С”С‚СЊСЃСЏ РѕРґРЅРёРј СЃР»РѕРІРѕРј
    private static string[] Tokenize(string input)
    {
        var tokens = new List<string>();
        var current = new System.Text.StringBuilder();
        bool inQuotes = false;

        foreach (char c in input)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (char.IsWhiteSpace(c) && !inQuotes)
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }
                continue;
            }

            current.Append(c);
        }

        if (current.Length > 0)
            tokens.Add(current.ToString());

        return tokens.ToArray();
    }

    private static void PrintHelp()
    {
        Console.WriteLine("  list                                   - IOrderStore.List()");
        Console.WriteLine("  get <id>                               - IOrderStore.GetById()");
        Console.WriteLine("  add <customerId>                       - СЃС‚РІРѕСЂРёС‚Рё Р·Р°РјРѕРІР»РµРЅРЅСЏ (Add + РїРѕРґС–СЏ Created)");
        Console.WriteLine("  line <id> <productId> \"РЅР°Р·РІР°\" <С†С–РЅР°> <Рє-СЃС‚СЊ> - РґРѕРґР°С‚Рё СЂСЏРґРѕРє (Update + РїРѕРґС–СЏ LineAdded)");
        Console.WriteLine("  confirm <id>                           - РїС–РґС‚РІРµСЂРґРёС‚Рё (РїРѕРґС–СЏ Confirmed)");
        Console.WriteLine("  cancel <id>                            - СЃРєР°СЃСѓРІР°С‚Рё (РїРѕРґС–СЏ Cancelled)");
        Console.WriteLine("  remove <id>                            - IOrderStore.Remove() (РїРѕРґС–СЏ Removed)");
        Console.WriteLine("  search <РєСЂРёС‚РµСЂС–Р№> [Р·РЅР°С‡РµРЅРЅСЏ]           - Search(Func<Order,bool>)");
        Console.WriteLine("       РєСЂРёС‚РµСЂС–С—: confirmed, draft, cancelled, customer, min-total, max-total, min-lines");
        Console.WriteLine("  import [С„Р°Р№Р».csv] [customerId]         - С–РјРїРѕСЂС‚ CSV С–Р· РЅРµРіР°Р№РЅРёРј Р·РІС–С‚РѕРј Action<string>");
        Console.WriteLine("  log on | log off                       - РїС–РґРїРёСЃРєР° / РІС–РґРїРёСЃРєР° Р»РѕРіРµСЂР° РІС–Рґ РїРѕРґС–С—");
        Console.WriteLine("  events                                 - Р»С–С‡РёР»СЊРЅРёРє РїРѕРґС–Р№");
        Console.WriteLine("  exit                                   - РІРёС…С–Рґ");
    }
}


