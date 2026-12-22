# task-tracker
Трекер задач для небольшой команды.

## Локальный запуск

### Backend API

Запустите API в HTTPS-профиле из корня репозитория:

```powershell
dotnet run --project .\src\TaskTracker.Api --launch-profile https
```

Профиль использует `https://localhost:7211` и `http://localhost:5073`.

### Frontend в режиме разработки

В отдельном терминале:

```powershell
Copy-Item .\frontend\.env.example .\frontend\.env
Set-Location .\frontend
npm install
npm run dev
```

Vite откроет frontend по адресу `http://localhost:5173`. Запросы `/api` проксируются на HTTPS API; адрес прокси можно изменить через `TASKTRACKER_API_PROXY` в `frontend/.env`. CORS для локальной разработки не требуется.

`VITE_API_BASE_URL` по умолчанию пустой, поэтому приложение использует same-origin URL: Vite прокси в разработке и API-хост в production. Задавайте его только при отдельном размещении API; для cross-origin конфигурации backend должен разрешать соответствующий origin и credentials.

### Production frontend

Соберите frontend перед запуском или публикацией API:

```powershell
Set-Location .\frontend
npm run build
Set-Location ..
dotnet publish .\src\TaskTracker.Api -c Release
```

Vite записывает сгенерированные файлы в `src/TaskTracker.Api/wwwroot`; каталог исключён из Git. ASP.NET Core раздаёт их как статические файлы и обслуживает маршруты frontend через `index.html`.
