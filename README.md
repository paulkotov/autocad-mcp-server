# autocad-mcp-server

MCP-сервер для AutoCAD 2024. Клиент AI говорит с Node-процессом по stdio. Node поднимает WebSocket `ws://127.0.0.1:8081`. Плагин внутри AutoCAD подключается как клиент и выполняет JSON-RPC на главном потоке.

Порт 8081, чтобы не пересекаться с Revit MCP на 8080.

## Сборка

Нужны Node.js 20+, .NET SDK и AutoCAD 2024. Сборки AutoCAD берутся из `C:\Program Files\Autodesk\AutoCAD 2024`. Другой каталог задаётся так: `dotnet build -p:AutoCADDir="D:\Autodesk\AutoCAD 2024"`.

```powershell
cd server
npm install
npm test
npm run build

cd ..
dotnet test AutoCADCommandModel.Tests
dotnet build AutoCADConnector
```

Сборка `AutoCADConnector` копирует bundle в `%AppData%\Autodesk\ApplicationPlugins\AutoCADConnector.bundle`. После этого перезапустите AutoCAD 2024: плагин грузится сам.

## Cursor

Соберите сервер и добавьте в `.cursor/mcp.json` (файл локальный и в git не входит):

```json
{
  "mcpServers": {
    "autocad-mcp-server": {
      "command": "node",
      "args": ["C:\\Projects\\Programming\\My\\autocad-mcp-server\\server\\build\\index.js"],
      "env": { "AUTOCAD_WS_PORT": "8081" }
    }
  }
}
```

В AutoCAD откройте чертёж и на ленте **MCP** нажмите **Connect**. Пока Connect не нажат, команды возвращают код `-32003`.

## Команды

| Tool | Что делает |
| --- | --- |
| `say-hello` | Ответ в Node, AutoCAD не нужен |
| `ping` | Проверка, что AutoCAD слушает |
| `get-autocad-version` | `PRODUCT`, `ACADVER`, релиз `2024` |
| `get-document-info` | Имя, путь, единицы, пространство |
| `get-layers` | Слои активного чертежа |
| `get-entity-summary` | Счётчики DXF-имён в текущем пространстве |
| `get-selection` | Текущий pickfirst, без запроса на экране |
| `create-line` | Линия в текущем пространстве |
| `create-circle` | Круг |
| `create-text` | Однострочный текст |
| `set-entity-properties` | Слой, цвет ACI 0–256 или тип линии по handle |

Слой и тип линии должны уже существовать. Handle — hex-строка. Координаты в мировой системе, `z` по умолчанию 0.

## Ручная проверка

На пустом чертеже AutoCAD 2024:

1. Bundle загружается при старте, на ленте есть вкладка MCP.
2. До Connect команда `ping` возвращает `-32003`. После Connect проходит. Disconnect снова даёт `-32003`.
3. Проходят `get-autocad-version`, `get-document-info`, `get-layers`, `get-entity-summary`, `get-selection`.
4. `create-line`, `create-circle` и `create-text` возвращают handle, объекты видны в текущем пространстве.
5. `set-entity-properties` меняет слой, цвет и тип линии.
6. Неизвестный слой не меняет чертёж и возвращает `-32602`.

Лог плагина: `%AppData%\Autodesk\ApplicationPlugins\AutoCADConnector.bundle\Contents\Logs\connector.log`.
