# Bread Launcher

**Свежая сборка. Твой Minecraft**

Предварительная версия для Windows 11 x64. [Состояние и границы проверки](STATUS.md) · [Сборки Windows](https://github.com/xxleeeb-arch/Bread-Launcher/actions/workflows/windows.yml) · [Дизайн](https://www.figma.com/design/I3pyk2K759z2Il5R1uYGSs)

Это независимый проект. Он не связан с Mojang или Microsoft и не одобрен ими. Лицензия на Minecraft приобретается отдельно. Игровые файлы, аккаунты и ключи в комплект не входят.

## Запуск

В проверенном запуске GitHub Actions откройте артефакт **bread-windows**. Для скачивания артефакта Actions GitHub может потребовать вход.

- Запустите **Bread.exe** двойным щелчком. Файл содержит .NET, ядро Blood и локальный интерфейс. Зависимости распаковываются самим .NET в пользовательский каталог временных файлов. Внешний браузер для интерфейса не нужен.
- **BreadSetup.exe** ставит приложение в `%LOCALAPPDATA%\Programs\Bread Launcher` и добавляет ярлык в меню «Пуск». Права администратора не нужны.
- **Bread-Portable-win-x64.zip** содержит один EXE для запуска без установки. Данные профиля в текущей версии всегда остаются в `%LOCALAPPDATA%\BreadLauncher`. Архив не переносит миры и вход между компьютерами.
- Проверьте контрольные суммы из `SHA256SUMS.txt`. Сборка для проверки пока без подписи Authenticode. Не отключайте защиту Windows.
- Нужен [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/), обычно уже установленный в Windows 11.

Потяните за правый край боковой панели, чтобы изменить ширину. При сужении останутся только значки. Двойным щелчком по краю можно вернуть исходную ширину. С клавиатуры выберите разделитель через Tab и используйте ← и →, с Shift шаг увеличится. Enter сбрасывает ширину, Escape отменяет перетаскивание.

## Оформление и память

В «Настройки → Оформление → Стекло» есть три режима. «Выключено» оставляет непрозрачные поверхности. «Базовое» сохраняет прежний эффект CSS и SVG. Liquid Glass использует `liquid-glass-react`. Режим слабого GPU отключает дорогие фильтры. В системном режиме уменьшения движения и при выключенных анимациях выделение вкладки перемещается мгновенно.

В создании и изменении сборки перетащите ползунок «Память для игры» или нажмите на подпись в ГБ под ним. Справа доступно точное значение в МБ. Ползунок работает и со стрелками. Нажмите «Сохранить». Значение передаётся в параметр максимальной памяти Java для этой сборки.

## Первые шаги

1. В «Сборках» создайте профиль. Выберите канал, Minecraft и загрузчик. Для теста подойдёт Vanilla 1.21.1. Кнопка «Установить» скачивает клиент, Java и библиотеки без входа. В «Загрузках» показываются этап установки и объём передачи. При установке библиотек и ресурсов процент считается по числу готовых файлов, включая уже проверенные на диске. Скорость учитывает только полученные из сети байты.
2. В «Каталоге» выберите целевую сборку. Нажмите «Установить» рядом с названием проекта для выбора последнего подходящего стабильного релиза и обязательных зависимостей. При отсутствии стабильного варианта лаунчер предложит проверить «Версии». Там же можно выбрать необязательные зависимости. У модпаков остаётся предпросмотр перед импортом. Если автор ограничил загрузку на CurseForge, выберите полученный с сайта файл вручную. Совпадение версии игры и загрузчика не гарантирует совместимость всех модов. Устанавливайте только доверенные моды, так как они запускают код на вашем компьютере.
3. В «Скинах» можно импортировать PNG, рисовать по развёртке, проверить вид в 3D и экспортировать рисунок. Локальный плащ виден только в редакторе.
4. Для игры через Bread нужен зарегистрированный клиент Microsoft и аккаунт с правом на Java Edition. Без регистрации в «Аккаунтах» доступен переход к официальному Minecraft Launcher. Аккаунты и установки официального приложения не копируются.
5. Перед сменой версии или загрузчика создаётся резервная копия. Удалённая сборка перемещается в `games/trash`. Перед очисткой каталога игр сохраните свои миры отдельно.

## Сборка из исходников

Понадобятся PowerShell 7, Git, [Blood 0.0.28](https://github.com/anomalyco/blood/releases/tag/v0.0.28) из официального архива Windows x86_64, LLVM с clang и lld-link, библиотеки MSVC и Windows SDK, .NET SDK 10.0.405 x64, Node.js 24 или 26 и npm. Проверьте пути компилятора в [Windows workflow](.github/workflows/windows.yml). Для установщика используется системный .NET Framework 4.x csc. Зафиксированные версии пакетов находятся в `host/packages.lock.json` и `package-lock.json`.

```powershell
git clone --branch feat/windows-bread https://github.com/xxleeeb-arch/Bread-Launcher.git
Set-Location Bread-Launcher
blood --version
./build.ps1
Start-Process ./out/Bread.exe
```

Первая сборка восстанавливает пакеты с проверкой lock-файлов. Для следующих можно указать `-SkipRestore`. Ядро собирается с `BLOOD_CPU=x86-64`. При сборке вне CI используйте окружение Developer PowerShell, добавив в PATH исполняемые файлы Blood и LLVM.

По умолчанию включена авторская иллюстрация мельницы. Для персональной сборки `./build.ps1 -WorkshopBackground` загружает и сверяет по SHA-256 статичную фотографию из галереи [Swamp Nighttime](https://steamcommunity.com/sharedfiles/filedetails/?id=2632049677) от Deku Scrub. [Иллюстрация Mariana Salimena / Mojang Studios](https://www.artstation.com/artwork/oArrvW). Права на публичное распространение изображения не подтверждены. Оно отсутствует в Git и в стандартной сборке Actions. Пользовательские JPG, PNG и WebP настраиваются отдельно.

## Проверки

```powershell
./probe/run.ps1
./probe/bench.ps1
Set-Location out
Start-Process ./Bread.exe -ArgumentList '--verify' -Wait -PassThru
Start-Process ./BreadSetup.exe -ArgumentList '--test' -Wait -PassThru
Start-Process ./Bread.exe -ArgumentList '--smoke' -Wait -PassThru
Start-Process ./Bread.exe -ArgumentList '--smoke --quick' -Wait -PassThru
Start-Process ./Bread.exe -ArgumentList '--integration --packs' -Wait -PassThru
Start-Process ./Bread.exe -ArgumentList '--integration' -Wait -PassThru
Start-Process ./Bread.exe -ArgumentList '--integration --loaders' -Wait -PassThru
Start-Process ./Bread.exe -ArgumentList '--integration --versions' -Wait -PassThru
Start-Process ./Bread.exe -ArgumentList '--integration --progress' -Wait -PassThru
Start-Process ./Bread.exe -ArgumentList '--smoke --rail-save' -Wait -PassThru
Start-Process ./Bread.exe -ArgumentList '--smoke --rail-check' -Wait -PassThru
dotnet run --project ../tests/Transfers -c Release
```

Для тестов коды завершения должны быть равны 0. В `out` сохраняются `smoke.log`, снимки, `packs.log` и `integration.log`. UI-тест использует отдельный профиль. Интеграционные тесты используют отдельные `pack-data` и `integration-data`, реальные сети и несколько гигабайт места. Сначала установите Vanilla через `--integration`. Проверка загрузчиков повторно использует её файлы. Ни один тест не подставляет чужой аккаунт и не подтверждает запуск лицензированной игры без пользователя.

## Принцип работы

В `core` лежит нативное ядро Blood. Адаптеры в `host` обслуживают Windows, WebView2, сеть, аккаунты и взаимодействие с CmlLib. Локальный интерфейс находится в `ui` и `web`. Через WebView2 проходят только команды из закрытого списка. Для OAuth открывается системный браузер. В `installer` и `tools` находятся установщик и упаковка.

Подробности доступа и выпуска приведены в [документации](docs/INTEGRATIONS.md).
