# Учебные PR и правильные ответы

PR открыты в форке [TheJubadze/eShopOnWeb](https://github.com/TheJubadze/eShopOnWeb). Агенту этот файл не передаётся: по нему проверяется качество ревью.

## PR 1. Reuse AddItem when transferring the basket

[Ссылка](https://github.com/TheJubadze/eShopOnWeb/pull/1) · критичная ошибка · не сливать

- **Что изменено:** в `BasketService.TransferBasketAsync` вызов `MergeItem` заменён на `AddItem`, удалён тест `CapsMergedQuantityAtMaxInsteadOfThrowing`.
- **Ошибка:** `MergeItem` ограничивал строку корзины 999 штуками, а `AddItem` при превышении бросает исключение.
- **Цепочка:** `LoginModel.OnPostAsync` → `TransferAnonymousBasketToUserAsync` → `BasketService.TransferBasketAsync` → `Basket.AddItem` → `BasketItem.AddQuantity`.
- **Последствие:** вход пользователя завершается ошибкой, если гостевая и сохранённая корзины в сумме дают больше 999 штук одного товара.
- **Подсказки в diff:** удалённый комментарий и удалённый тест.
- **Как подтверждено:** чтением кода. Запуском пока не проверено.
