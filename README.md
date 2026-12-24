# Ёл — бозии кушодаҷаҳон дар деҳаи Ёл (ноҳияи Шамсиддин Шоҳин, Хатлон)

Unity 6 (URP), C#. Харита аз маълумоти воқеии ройгон сохта мешавад.

## Сохтор
- `src/Yol.Core` — ядрои бозӣ бе Unity (netstandard2.1): релеф, роҳҳо, бархӯрд, физикаи мошин, одам, сокинон.
- `src/MapBuilder` — асбоби консолӣ: маълумотро ба `data/raw` мекашад, харитаро ба `data/out` ва `unity/Yol/Assets/Resources` менависад.
- `unity/Yol` — лоиҳаи Unity; тамоми саҳна ҳангоми оғоз аз код сохта мешавад.
- `data/places.json` — нишонаҳои дастӣ: `[{ "kind": "school|mosque|shop", "name": "...", "lat": .., "lon": .. }]`.

## Харитаро аз нав сохтан
    ~/.dotnet/dotnet run --project src/MapBuilder -c Release            # OSM ҳар дафъа аз нав хонда мешавад
    ~/.dotnet/dotnet run --project src/MapBuilder -c Release -- --offline
    ~/.dotnet/dotnet run --project src/MapBuilder -c Release -- sim      # санҷиши ядро бе графика
Пешнамоиш: `data/out/preview.png`.

## Чӣ воқеӣ аст
- Воқеӣ: шакли релеф (SRTM ~30 м), ранги замин (Sentinel-2, 2016), роҳҳо ва биноҳои OpenStreetMap, мавқеи нишонаҳо.
- Воқеӣ НЕСТ: дарахтон (аз рӯи сабзии акси моҳвора ҷойгир мешаванд), навъи рӯйпӯши роҳ (дар OSM қайд нашудааст),
  модели бинои нишонаҳое, ки танҳо нуқта доранд. Хонаҳо ҳеҷ гоҳ сохта (ихтироъ) намешаванд.
- Хонаҳоро дар https://www.openstreetmap.org/edit#map=17/37.7622/70.1885 кашед; MapBuilder дар иҷрои навбатӣ онҳоро мегирад.

## Сарчашмаҳо
© OpenStreetMap contributors (ODbL) · Sentinel-2 cloudless – https://s2maps.eu by EOX IT Services GmbH
(Contains modified Copernicus Sentinel data 2016) · Terrarium/SRTM elevation tiles · Quaternius (CC0).
