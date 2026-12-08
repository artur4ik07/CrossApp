\# CrossApp
Наскрізний проєкт з крос-платформного програмування.
Предметна область: Замовлення. Сутності: Customer, Product, Order, OrderLine.
Призначення: оформлення замовлень і підрахунок сум.



\## Структура solution



```

CrossApp/

├── CrossApp.sln

├── README.md

├── .gitignore

└── src/

&#x20;   ├── Core/   (class library: EnvironmentInfo, EnvironmentReport)

&#x20;   └── Cli/    (консольний застосунок, ProjectReference на Core)

```



Залежність одностороння: Cli → Core. Core не посилається на Cli, щоб уникнути циклічної залежності і щоб згодом підключити Core до Api та Blazor.



Домовленість про каталоги в Core на весь семестр:

\- `Core/Dto/` – record-типи формату даних (тиждень 3)

\- `Core/Domain/` – сутності з поведінкою та інваріантами (тиждень 4)

\- `Core/Storage/` – реалізації сховищ (тиждень 5)



\## Запуск
dotnet build
dotnet run --project src/Cli

dotnet run --project src/Cli -- --json



\## Публікація



```

dotnet publish src/Cli -c Release -r win-x64 --self-contained true  -o publish/sc

dotnet publish src/Cli -c Release -r win-x64 --self-contained false -o publish/fd

.\\publish\\sc\\Cli.exe

.\\publish\\fd\\Cli.exe

```



\### Порівняння режимів (ЛР2)



| RID     | Режим               | Розмір publish | Файлів | Потрібен встановлений runtime |

|---------|---------------------|----------------|--------|-------------------------------|

| win-x64 | self-contained      | 74,50 МБ       | 191    | ні                            |

| win-x64 | framework-dependent | 0,18 МБ        | 7      | так (.NET 9)                  |



\*\*Self-contained\*\* містить у каталозі .NET Runtime, тому він великий і працює на комп'ютері без .NET, але створюється під конкретну RID.

\*\*Framework-dependent\*\* містить лише код застосунку та залежності, тому він малий, але потребує встановленого .NET Runtime відповідної версії.



\## Середовище
.NET SDK 9.0.100, Windows x64. Core збирається під net8.0 і net9.0 (multi-targeting), Cli під net9.0.



\## Додаткове завдання: Порівняння розмірів publish

\* \*\*win-x64\*\*: \~74.48 MB (78 097 005 байт)

\* \*\*linux-x64\*\*: \~76.00 MB (79 640 536 байт)\[cite: 1]

## lab1 test


## Доменна модель (ЛР4): Order + OrderLine

Сутності в src/Core/Domain/. Order — агрегат з інкапсульованою колекцією рядків,
створюється лише через фабричний метод Order.Create(), конструктор приватний.

Інваріанти:

| # | Правило                                                  | Тип винятку                   | Метод           |
|---|-----------------------------------------------------------|--------------------------------|------------------|
| 1 | Id замовлення не порожній                                  | ArgumentException              | Order.Create     |
| 2 | CustomerId не порожній                                     | ArgumentException              | Order.Create     |
| 3 | ProductId рядка не порожній                                | ArgumentException              | Order.AddLine    |
| 4 | ProductName рядка не порожня                               | ArgumentException              | Order.AddLine    |
| 5 | Кількість у рядку > 0                                       | ArgumentOutOfRangeException    | Order.AddLine    |
| 6 | Ціна у рядку >= 0                                           | ArgumentOutOfRangeException    | Order.AddLine    |
| 7 | Не можна додати рядок до підтвердженого замовлення          | InvalidOperationException      | Order.AddLine    |
| 8 | Не можна підтвердити замовлення без жодного рядка            | InvalidOperationException      | Order.Confirm    |
| 9 | Не можна підтвердити вже підтверджене замовлення             | InvalidOperationException      | Order.Confirm    |

Мапінг Order <-> OrderDto реалізовано через ToDto()/FromDto(); FromDto відновлює
сутність через Create+AddLine+Confirm, тому проходить ті самі перевірки, що й
при першому створенні.

## Сервісний шар (ЛР5): IOrderStore + OrderService

Інтерфейс src/Core/Abstractions/IOrderStore.cs: List(), GetById(id), Add(item),
Update(item), Remove(id).

Дві реалізації (src/Core/Storage/):
- InMemoryOrderStore — Dictionary<string, Order> у пам'яті, дані зникають після
  завершення процесу; заповнюється початковими даними з SampleData.Orders().
- FileOrderStore — кеш у пам'яті + серіалізація у JSON (через OrderDto) у файл
  data/catalog.json; дозавантаження при першому зверненні, запис на диск після
  кожної зміни (Add/Update/Remove).

Сервіс src/Core/Services/OrderService.cs залежить лише від IOrderStore (не від
конкретної реалізації): CreateOrder(customerId), AddLine(orderId, ...),
Confirm(orderId), All(), Find(id).

Composition root — src/Cli/Program.cs, блок --store: тут і лише тут
створюються конкретні класи (InMemoryOrderStore / FileOrderStore) залежно від
прапорця --file.

Запуск:
    dotnet run --project src/Cli -- --store          # InMemoryOrderStore
    dotnet run --project src/Cli -- --store --file    # FileOrderStore

Схема залежностей: Cli -> OrderService -> IOrderStore -> InMemoryOrderStore | FileOrderStore

## Додаткові завдання (ЛР5)

1. **CachingOrderStore** (src/Core/Storage/CachingOrderStore.cs) — декоратор над
   IOrderStore: кешує результат List(), скидає кеш при Add/Update/Remove.
2. **OrderService.Search(Func<Order, bool>)** — пошук за довільним предикатом
   без розширення самого інтерфейсу IOrderStore.
3. **OrderStoreFactory.Create(args)** (src/Core/Storage/OrderStoreFactory.cs) —
   винесена з Program.cs логіка вибору реалізації (--file, --cache). На
   відміну від варіанта "усе в Program.cs" (блок --store), фабрика дозволяє
   повторно використати ту саму логіку вибору сховища з кількох місць
   (наприклад, з тестів) без копіювання тернарного виразу.

Запуск: dotnet run --project src/Cli -- --store-advanced [--file] [--cache]

## Доменні події (ЛР6): OrderService.Changed

Подія: event EventHandler<OrderChangedEventArgs>? Changed у src/Core/Services/OrderService.cs.
Види змін (OrderChangeKind): Created, LineAdded, Confirmed — підіймаються лише
після успішної зміни стану (OnChanged викликається останнім рядком методу,
після _store.Update/_store.Add).

Дані події (OrderChangedEventArgs): OrderId, Kind, LinesCount, Total, At.

Підписники в Cli (--events):
- іменований локальний метод OnOrderChanged — виводить рядок у консоль і дописує
  у logs/app.log;
- лямбда-лічильник (_, _) => changes++ — демонструє замикання над зовнішньою
  змінною.

Відписка service.Changed -= OnOrderChanged демонструється явно: після неї консоль
і лог мовчать, але лямбда-лічильник і далі рахує події.

Майбутні підписники: на тижні 10 — логер проєкту Api, на тижні 12 — компонент
Blazor, що оновлюватиме таблицю замовлень. Жодних змін у Core для цього не
знадобиться, бо сервіс лише піднімає подію, не знаючи, хто і як її обробляє.

Запуск: dotnet run --project src/Cli -- --events

## Додаткові завдання (ЛР6)

1. **INotificationSink / ConsoleSink / FileSink** (src/Core/Notifications/) —
   альтернативний (не через event) спосіб сповіщення: OrderService отримує
   необов'язковий INotificationSink через конструктор (ручний DI тижня 5) і
   викликає sink.Notify(...) синхронно з OnChanged.

   Порівняння з подією (Changed):
   - event дозволяє підписати будь-яку кількість обробників (0, 1, багато),
     легко відписатися через -=; sink — завжди рівно один конкретний об'єкт,
     підміна можлива лише через новий new OrderService(...) у composition root.
   - event тримає Core повністю чистим від залежностей на спосіб виводу;
     ConsoleSink/FileSink — явні, тестовані класи, тому ConsoleSink.Notify
     навмисно викликає Console.WriteLine (єдине усвідомлене виключення з
     правила "Core не пише в консоль", бо це його єдине призначення).
   - sink зручніший, коли потрібен рівно один канал виводу, визначений наперед;
     event зручніший, коли кількість і тип підписників невідомі заздалегідь
     (саме тому в основній частині лабораторної обрано event).

   Запуск: dotnet run --project src/Cli -- --sink [--file-sink]

2. **Action<string> у ProductCsvImporter.Load(path, onSkipped)** — друге
   перевантаження методу з тижня 3: викликає переданий делегат одразу для
   кожного пропущеного рядка під час парсингу, а не лише в підсумковому
   ImportResult.Errors після завершення циклу.

   Запуск: dotnet run --project src/Cli -- --import-report

## LINQ-звіти (ЛР7)

Звіти реалізовані в src/Core/Reports/ReportService.cs, приймають IEnumerable<Order>
і повертають IReadOnlyList<DTO> (OrderReportLine, StatusGroupSummary,
CustomerOrdersSummary) — внутрішня доменна модель не витікає назовні.

Підкоманди Cli (dotnet run --project src/Cli -- report-...):
- report-top      — топ-5 замовлень за сумою (TopBy extension-метод)
- report-ext      — топ-3 замовлень за кількістю позицій (той самий TopBy)
- report-high     — замовлення із сумою >= порогу (Where + сортування + проєкція)
- report-groups   — розподіл за статусами (GroupBy, method syntax)
- report-query    — те саме через query syntax (from ... group ... into ...)
- report-join     — GroupJoin клієнтів і замовлень (клієнт лишається в звіті
                     навіть без жодного замовлення — на відміну від Join)
- report-sum      — агрегати: кількість, сума, середній чек, максимальний чек
- report-bench    — Stopwatch-порівняння LINQ з ToList() у середині ланцюжка
                     і без нього на 100 000 згенерованих записах
- report-deferred — демонстрація відкладеного виконання

### Відкладене виконання: пояснення чисел

dotnet run --project src/Cli -- report-deferred дає послідовність
10 -> 11 -> 11:

1. var query = source.Where(...) лише будує опис запиту, нічого не виконує.
2. Перший query.Count() запускає перебір джерела (10 елементів відповідають
   умові на той момент).
3. Після source.Add(extra) джерело має на один елемент більше. Другий виклик
   query.Count() знову перебирає джерело (бо Where не кешує результат) і
   бачить уже 11 елементів, що відповідають умові, — звідси різниця 10 -> 11.
4. var snapshot = query.ToList() матеріалізує результат один раз. Подальший
   source.Clear() більше не впливає на snapshot, бо Count властивості
   List<T> не перераховує джерело — звідси 11 без змін.

Висновок: Where/Select самі по собі не містять результату, лише опис
запиту; результат з'являється тільки під час foreach або виклику
завершального оператора (Count(), ToList(), Sum() тощо).

### Звіти ЛР7 у shell

Команди: customer, report top|ext|high|groups|query|sum|join|deferred|bench.
Звіти рахуються над реальним вмістом сховища (service.All()), а не над SampleData:
замовлення, створені або видалені в сеансі, одразу видно у звітах.
report deferred показує відкладене виконання: Count() до і після зміни джерела та знімок ToList().

## Конфігурація та Secrets (ЛР9)

Застосунок завантажує налаштування у такому порядку пріоритету (кожне наступне джерело перекриває попереднє):
1. `appsettings.json` (базові налаштування для Production)
2. `appsettings.{CROSSAPP_ENVIRONMENT}.json` (за замовчуванням `Development`)
3. `user-secrets` (локальні секрети розробника поза репозиторієм)
4. Змінні середовища з префіксом `CROSSAPP_` (або спрощена змінна `CROSSAPP_DATA_PATH`)
5. Аргументи командного рядка

### Таблиця ключів конфігурації

| Ключ у JSON | Змінна середовища | Опис | Значення за замовчуванням |
| :--- | :--- | :--- | :--- |
| `EnvironmentName` | `CROSSAPP_EnvironmentName` | Назва середовища виконання | `Production` / `Development` |
| `Logging:MinimumLevel` | `CROSSAPP_Logging__MinimumLevel` | Мінімальний рівень логування | `Warning` / `Debug` |
| `Storage:DataPath` | `CROSSAPP_Storage__DataPath` або `CROSSAPP_DATA_PATH` | Каталог збереження даних | `data` |
| `Storage:FileName` | `CROSSAPP_Storage__FileName` | Ім'я JSON-файлу сховища | `orders.json` |
| `Orders:Currency` | `CROSSAPP_Orders__Currency` | Валюта замовлень | `UAH` |
| `Integration:ApiKey` | `CROSSAPP_Integration__ApiKey` | Секретний ключ інтеграції (задається через `user-secrets`) | *(не задано)* |

### Приклади запуску та перевизначення змінних

* **PowerShell (Windows):**
  ` = "C:\Temp\crossapp_data";  = "prod-secret-key"; dotnet run --project src/Cli -- export`
* **Bash (Linux / macOS):**
  `CROSSAPP_DATA_PATH=/tmp/crossapp_data CROSSAPP_Integration__ApiKey=prod-secret-key dotnet run --project src/Cli -- export`

## HTTP API та Scalar UI (ЛР10)

API працює на порту **5080** (http://localhost:5080).
Інтерактивна документація Scalar UI доступна у середовищі Development за адресою: http://localhost:5080/scalar/v1 (специфікація OpenAPI: /openapi/v1.json).

### Запуск API
dotnet run --project src/Api --urls http://localhost:5080

### Приклади запитів (curl.exe)
* Отримати список: curl.exe -i http://localhost:5080/api/orders
* Створити (201): curl.exe -i -X POST http://localhost:5080/api/orders -H "Content-Type: application/json" -d "{\"customerId\":\"C-500\",\"lines\":[{\"productId\":\"P-01\",\"productName\":\"Кобзар\",\"price\":249.00,\"quantity\":2}]}"
* Помилка валідації (400): curl.exe -i -X POST http://localhost:5080/api/orders -H "Content-Type: application/json" -d "{\"customerId\":\"\",\"lines\":[]}"

## База даних SQLite та міграції EF Core (ЛР11)

Рядок підключення задається у `src/Api/appsettings.json` через ключ `ConnectionStrings:AppDb` (за замовчуванням `Data Source=../../data/app.db`).

### Команди міграцій EF Core
* Створити міграцію: `dotnet ef migrations add InitialCreate --project src/Infrastructure --startup-project src/Api`
* Застосувати міграції: `dotnet ef database update --project src/Infrastructure --startup-project src/Api`
* Скинути та перестворити БД: видалити файл `data/app.db` (або `dotnet ef database drop --force --project src/Infrastructure --startup-project src/Api`) і виконати `dotnet ef database update`.

## Blazor Web App клієнт (ЛР12)

Проєкт `src/Web` створено в режимі **Blazor Web App (Interactive Server)** на порту **5090** (`http://localhost:5090`).
У режимі `InteractiveServer` C#-код компонентів і `HttpClient` виконуються на сервері Web (server-to-server запити до API), а браузер отримує оновлення DOM через SignalR. Політика CORS (`Cors:WebOrigin` = `http://localhost:5090`) у `src/Api` налаштована для сумісності з браузерними клієнтами (наприклад, Blazor WebAssembly).

### Запуск двох процесів
* **Термінал 1 (API, порт 5080):** `dotnet run --project src/Api --urls http://localhost:5080`
* **Термінал 2 (Web, порт 5090):** `dotnet run --project src/Web --urls http://localhost:5090`

### Ключі конфігурації
* `src/Web/appsettings.json` -> `Api:BaseUrl`: `http://localhost:5080`
* `src/Api/appsettings.json` -> `Cors:WebOrigin`: `http://localhost:5090`

### Додаткові можливості ЛР12
* **Спільний проєкт `src/Contracts`:** містить спільні транспортні DTO (`SaveOrderRequest`, `OrderResponseDto`, `PagedOrdersResponse`, `ValidationProblemResponse`), які одночасно використовують `src/Api`, `src/Web` та `tests/Api.Tests`.
  * *Плюси зв'язування:* сувора типізація під час компіляції (компілятор одразу виявляє розбіжність імен або типів полів без ручного дублювання коду).
  * *Мінуси зв'язування:* жорстке бінарне/версійне зчеплення клієнта та сервера (зміна DTO вимагає перекомпіляції та одночасного оновлення обох сторін, а клієнти іншими мовами програмування не можуть використати C#-бібліотеку напряму).
* **Пошук і сортування на боці API:** `GET /api/orders` приймає query-параметри `search`, `sortBy` (`id`, `customerId`, `status`, `total`) та `sortDir` (`asc`, `desc`).
* **Видалення з підтвердженням:** сторінка `/orders` підтримує двокрокове видалення (`Видалити` -> `Так` / `Ні`) з миттєвим оновленням списку в DOM без перезавантаження сторінки.
* **Скасування запитів:** у компонентах `Orders.razor` та `OrderEdit.razor` реалізовано `IDisposable` із `CancellationTokenSource` для скасування незавершених HTTP-запитів при швидкому переході між сторінками.

## Архітектура та залежності шарів (ЛР13)

Залежності у рішенні спрямовані суворо всередину — до доменної моделі:
* `Core` — доменні сутності (`Order`, `OrderLine`), бізнес-правила, інтерфейс `IOrderStore` та `DomainException` (не залежить від жодного зовнішнього проєкту чи пакету).
* `Infrastructure` -> `Core` (EF Core, `AppDbContext`, міграції SQLite та реалізація `EfOrderStore`).
* `Contracts` — спільні транспортні DTO (не залежить від зовнішніх проєктів).
* `Api` -> `Core`, `Infrastructure`, `Contracts` (Minimal API, валідація, уніфікований `ProblemDetails` RFC 9457, DI).
* `Cli` -> `Core` (консольний клієнт).
* `Web` -> `Contracts` (Blazor Web App InteractiveServer; взаємодіє з `Api` виключно через HTTP без посилань на `Core` чи `Infrastructure`).
* `Core.Tests` -> `Core`; `Api.Tests` -> `Api`, `Contracts`.

### Додаткові вдосконалення архітектури (ЛР13)
* **Єдині налаштування збірки (`Directory.Build.props`):** у корені репозиторію задано `LangVersion=latest`, `Nullable=enable`, `TreatWarningsAsErrors=true`, `EnableNETAnalyzers=true` та `AnalysisLevel=latest-recommended` для всіх проєктів рішення.
* **Архітектурний тест-«вартовий» (`ArchitectureGuardTests`):** автоматично перевіряє рефлексією, що збірка `Core` не посилається на `Microsoft.EntityFrameworkCore*`, `Microsoft.AspNetCore*` або зовнішні шари (`Infrastructure`, `Api`, `Web`).
* **Версіонування маршрутів (`/api/v1/orders`):**
  * Усі ендпоінти замовлень розміщено під префіксом `/api/v1/orders`.
  * *Що буде з `v1` після змін контракту:* зворотньо-сумісні (неруйнівні) розширення — наприклад, додавання нових необов'язкових полів у JSON-відповідь або нових query-параметрів — вносяться безпосередньо у `v1`, не ламаючи наявних клієнтів. У разі руйнівних змін (видалення/перейменування полів, зміна типів або бізнес-семантики маршруту) створюється нова група маршрутів `/api/v2/orders`, а `/api/v1/orders` продовжує працювати паралельно протягом перехідного періоду (deprecation) із поверненням заголовка `Deprecation: true` до повного переведення клієнтів на `v2`.

## Запуск у Docker (ЛР14)

Проєкт `Api` упаковано у multi-stage Docker-образ на базі `mcr.microsoft.com/dotnet/aspnet:9.0` (фінальний образ містить лише скомпільовані бібліотеки та ASP.NET Core Runtime без SDK і вихідного коду).

### Основні команди Docker Compose
* **Зібрати образ і запустити у фоні:** `docker compose up --build -d`
* **Переглянути стан контейнерів:** `docker compose ps`
* **Переглянути логи API:** `docker compose logs -f api`
* **Зупинити контейнери (дані у `./data/app.db` зберігаються):** `docker compose down`
* **Зупинити контейнери та видалити named volumes:** `docker compose down -v`

### Доступ, персистентність і налаштування
* **Адреса API з хоста:** `http://localhost:8080/health` (повертає `Healthy` зі статусом `200`) та `http://localhost:8080/api/v1/orders`.
* **Якщо порт 8080 зайнятий:** змініть ліву частину зіставлення портів у `docker-compose.yml`, наприклад на `"8081:8080"`, без перезбирання коду.
* **Міграції та БД:** при запуску контейнера `Program.cs` автоматично виконує `db.Database.Migrate()`, створюючи файл SQLite `/app/data/app.db`, який через bind mount `./data:/app/data` фізично зберігається на хості та переживає видалення/перезапуск контейнера.
* **Підключення Web-клієнта:** для роботи `src/Web` із контейнером вкажіть у `src/Web/appsettings.json` адресу `"Api": { "BaseUrl": "http://localhost:8080" }`.

### Додаткові можливості Docker (ЛР14)
* **Повний стек (`api` + `web`) однією командою:** у `docker-compose.yml` додано сервіс `web` (`Dockerfile.web`), який звертається до API по внутрішній мережі Compose за адресою `http://api:8080` (`Api__BaseUrl=http://api:8080`). Вебінтерфейс доступний із хоста за адресою `http://localhost:8090/orders`.
* **Конфігурація через `.env`:** порти `API_PORT=8080`, `WEB_PORT=8090` та назва БД `DB_FILE=app.db` задаються у локальному `.env` (виключено з Git, приклад у `.env.example`) і підставляються у `docker-compose.yml` через ``.
* **Багатоплатформна збірка (Multi-arch):** для підтримки одночасно серверів Linux x86_64 та процесорів ARM64 (Apple Silicon M1–M4, AWS Graviton) використовується Buildx:
  ```bash
  docker buildx build --platform linux/amd64,linux/arm64 -t ghcr.io/artur4ik07/crossapp-api:v1 .
  ```
* **Публікація в GitHub Container Registry (GHCR):**
  ```bash
  echo $CR_PAT | docker login ghcr.io -u artur4ik07 --password-stdin
  docker tag crossapp-api:latest ghcr.io/artur4ik07/crossapp-api:v1
  docker push ghcr.io/artur4ik07/crossapp-api:v1
  ```
