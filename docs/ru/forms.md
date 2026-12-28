[English](../en/forms.md) | [简体中文](../zh-Hans/forms.md) | [繁體中文](../zh-Hant/forms.md) | [日本語](../ja/forms.md) | [Français](../fr/forms.md) | [Русский](./forms.md)

# ThreeStudio · Как создать приложение с двумя окнами

## Попробуйте шаблон

1. Нажмите **Ctrl+N**, выберите **Rust** и шаблон **Две формы · приветствие и результат**. Сохраните проект в новой папке. Вкладки над конструктором позволяют переключаться между `MainForm` и `ResultForm`.
2. Выберите `MainForm`, нажмите **F4** и щёлкните **Say hello**. Откроется окно результата с исходным текстом. При предварительном просмотре работают переходы между окнами, а код событий не выполняется. Закройте главное окно просмотра.
3. Установите [инструменты Rust](./publishing.md) и нажмите **F5**. Введите `Ada` и щёлкните **Say hello**. Обработчик `on_go` запишет `Hello, Ada` в `output`, затем откроется окно результата. Нажмите **Back**, чтобы скрыть его. При закрытии главного окна приложение завершит работу.
4. Запустите отладку клавишей **F9**, щёлкните кнопку в приложении и нажмите **F10**. Справа видны состояния окон и значения `output` до и после обработки события. **F5** продолжает выполнение, **Shift+F5** останавливает отладку.

## Добавьте окно настроек

Нажмите **Ctrl+Shift+N**, задайте новой форме идентификатор `Options` и примените изменение. Добавьте кнопку на `MainForm` и в поле **После нажатия** выберите `Options`. На форме `Options` добавьте кнопку и выберите **Скрыть эту форму** (`@hide`). Крестик в заголовке дополнительного окна также скрывает его. Введённые данные сохраняются до выхода из приложения.

Идентификаторы элементов уникальны в пределах проекта. Обработчик может обращаться по идентификатору даже к элементам скрытого окна. Посмотрите проект [LineTidy](../../Examples/LineTidy/project.three), его [код на Rust](../../Examples/LineTidy/main.rs) и [тесты](../../Examples/LineTidy/steps.json). Каждая функция в таблице принимает идентификатор формы.

| Язык | Показать | Скрыть | Проверить видимость |
| --- | --- | --- | --- |
| C / C++ / MASM x64 | `ui_show_form` | `ui_hide_form` | `ui_form_visible` |
| Rust / Python | `show_form` | `hide_form` | `form_visible` |
| C# / VB.NET | `ShowForm` | `HideForm` | `FormVisible` |
| Java | `showForm` | `hideForm` | `formVisible` |

Через [интерфейс JSON](./automation.md) доступны `form.add`, `form.set` и `form.remove`. При вызове `component.add` параметр `form` указывает, куда добавить элемент. Свойство кнопки `targetForm` задаёт окно для открытия. При переименовании формы ссылки кнопок обновляются. При удалении формы её элементы и ссылки на неё удаляются. Исходный код сохраняется, поэтому проверьте в нём идентификаторы.

## Проверьте переходы между окнами

Откройте PowerShell в каталоге с `three.exe` и создайте проект в новой папке.

```powershell
.\three.exe new "$HOME\HelloForms" --name HelloForms --lang rust --template forms
```

Сохраните массив в файле `$HOME\HelloForms\steps.json` в кодировке UTF-8. Последние два шага проверяют, что кнопка **Back** скрывает окно результата.

```json
[
  {"op":"expectForm","id":"ResultForm","visible":false},
  {"op":"setText","id":"name","text":"Ada"},
  {"op":"click","id":"go"},
  {"op":"expectForm","id":"ResultForm","visible":true},
  {"op":"expect","id":"output","properties":{"text":"Hello, Ada"}},
  {"op":"click","id":"back"},
  {"op":"expectForm","id":"ResultForm","visible":false}
]
```

Запустите тест. При успешной проверке значение `result.passed` будет `true`.

```powershell
.\three.exe test "$HOME\HelloForms" --steps "$HOME\HelloForms\steps.json" --json
```

## Разделите код по формам

В проекте Rust выберите `ResultForm` и нажмите **Ctrl+Shift+M**. Создайте `ResultForm.rs` и оставьте привязку к `ResultForm`. В конструкторе дважды щёлкните **Back**. Новый обработчик появится в этом файле. Существующие обработчики останутся на прежних местах. Для общих функций выберите «Общий код».

Переключайтесь между файлами с помощью **Ctrl+Tab**. В редакторе **Ctrl+Shift+F** запускает поиск по всем файлам. Щёлкните сообщение об ошибке или нажмите **F8**, чтобы открыть нужную строку. После изменения кода запустите сборку заново. При исключении модуля сохранённый файл остаётся на диске.

ThreeStudio размещает модули после `main.rs` в порядке, указанном в `project.three`. Файлы находятся в общей области видимости. В LineTidy модуль [Options.rs](../../Examples/LineTidy/Options.rs) читает настройки и при их сбросе вызывает `on_clean` из [main.rs](../../Examples/LineTidy/main.rs).

Чтобы создать модуль в PowerShell, выполните эти команды для нового проекта `HelloForms` до добавления модуля в конструкторе.

```powershell
.\three.exe add-module "$HOME\HelloForms" --source ResultForm.rs --form ResultForm
.\three.exe bind "$HOME\HelloForms" --id back
.\three.exe inspect "$HOME\HelloForms" --json
```

Интерфейс JSON поддерживает `module.add`, `module.remove` и `event.bind`. При вызове `code.set` укажите имя файла в `file`. Команда `project.get` возвращает основной код в `code` и остальные файлы в `moduleCode`. Для ошибок с известным местоположением массив `diagnostics` содержит `file`, `line`, `column` и `message`.

---

[Все руководства](../README.md) · [Первое приложение](./README.md) · [Командная строка и ИИ](./automation.md) · [Сборка и распространение](./publishing.md) · **Несколько форм**
