# Loathing — правила разработки

- Использовать Unity 6000.6.9f1 и Universal Render Pipeline; не менять версию редактора без отдельной задачи.
- Хранить игровые сцены в `Assets/_Project/Scenes`, код в `Assets/_Project/Scripts`, материалы в `Assets/_Project/Materials`, префабы в `Assets/_Project/Prefabs`.
- Сохранять `.meta` вместе с ресурсами и не удалять существующие ресурсы без согласования.
- Для ввода использовать установленный Input System. Проверять компиляцию и сцену в Play Mode перед коммитом.
- Не добавлять в Git `Library`, `Temp`, `Logs`, `Obj`, `Build` и `UserSettings`; не включать чужие локальные изменения.
- Работать в ветке задачи и не выполнять push или merge в `main` без прямого запроса.
