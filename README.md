# WebAppBuilder Designer

A WebAppBuilder Designer ASP.NET Core alkalmazások űrlapjainak és a hozzájuk tartozó szabályoknak a vizuális tervezésére szolgáló webalkalmazás. A tervező mentéskor C# forráskódot generál, amelyet a projekt Git-tárolójába tölt fel.

## Indítás

A futtatáshoz Docker és Docker Compose szükséges. Az alkalmazás x64-es Linuxon, illetve Windows alatt WSL-környezetben futtatható. Az indításhoz a 8080-as és a 8081-es portnak szabadnak kell lennie.

```bash
bash start.sh
```

Az első indítás több percet is igénybe vehet, mivel ekkor történik a szükséges Docker-image-ek letöltése és az alkalmazások fordítása. Az indítás befejeztével a terminálban megjelennek a bejelentkezéshez szükséges adatok.

Az alkalmazások az alábbi címeken érhetők el:

- http://localhost:8080 – tervezőalkalmazás
- http://localhost:8081 – demóalkalmazás, amelynek kezdőlapján az elkészült űrlapok listája található.

## Saját űrlap létrehozása és kipróbálása

1. A tervezőalkalmazásba történő bejelentkezés után nyissuk meg a Demo projektet, majd a `+ ViewModel` gombbal hozzunk létre egy új űrlapot. Az űrlap nevének `ViewModel`-re kell végződnie (például `OrderViewModel`), mivel a demóalkalmazás ez alapján azonosítja az űrlapokat.
2. Az eszköztárból húzzuk a kívánt mezőket az űrlapra. A kijelölt mező nevét, feliratát és típusát a jobb oldali tulajdonságpanelen állíthatjuk be.
3. Az űrlapot a ViewModel neve mellett megjelenő mentés ikonnal menthetjük el.
4. Az első mentést követően elérhetővé válik a Rules fül, amellyel megnyithatjuk a szabályszerkesztőt. A szabályokat vizuális blokkok összeállításával hozhatjuk létre, és az űrlaphoz hasonlóan a mentés ikonnal menthetjük el.
5. A terminálban minden mentést követően lefut egy git pull a forráskód frissítéséhez, majd a demóalkalmazás a dotnet run paranccsal újraindul.
6. Miután a terminálban megjelent a `Now listening on` üzenet, frissítsük a demóalkalmazás kezdőlapját. Az elkészült űrlap megjelenik a listában, és a hozzá tartozó szabályok is kipróbálhatók.

A mezők és a választható értékek nevei C#-azonosítóként szerepelnek a generált forráskódban, ezért nem tartalmazhatnak szóközt. A demóalkalmazásban már létezik a `Gender` és az `Address` típus, így ezek a nevek új választólisták vagy összetett típusok létrehozásakor nem használhatók. Utóbbi csak a jelenlegi implementáció korlátja, mivel az űrlaptervezőben a meglévő típusok újrafelhasználása nincs megvalósítva.

A demóalkalmazás két, egymásra épülő listát is tartalmaz, amelyeket a szabályszerkesztőben a `LIST` blokkba illesztett `external` blokkal rendelhetünk egy-egy szöveges mezőhöz: az `ILocations.GetCountries` az országokat, az `ILocations.GetCities` pedig a paraméterként átadott ország városait adja vissza. Ezek a szabályokban külső függőségként használhatók.

Amennyiben a generált forráskód fordítása sikertelen, a fordítási hibák a terminálban jelennek meg. A hibák javítása és az ismételt mentés után a demóalkalmazás automatikusan újraindul.

A generált forráskód egy helyi Git-tárolóba kerül, a GitHubra nem történik feltöltés.

## Leállítás

Az alábbi parancs leállítja a futtatási környezetet. A mentett űrlapok és szabályok megmaradnak, és a következő indításkor újra elérhetők.

```bash
docker compose -f tryout/docker-compose.yml stop
```

Amennyiben a mentett űrlapokra, szabályokra és a Docker-image-ekre sincs már szükség, az alábbi parancs azokat is törli:

```bash
docker compose -f tryout/docker-compose.yml down -v --rmi all
```

Amennyiben az alkalmazás indítása sikertelen, a hiba oka az alábbi paranccsal megjeleníthető naplóbejegyzések alapján deríthető ki:

```bash
docker compose -f tryout/docker-compose.yml logs
```