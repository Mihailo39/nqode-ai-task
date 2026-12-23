# <Naziv rešenja>

<Jedna rečenica: šta sistem radi i koji problem rešava.>

## Pokretanje

Potrebno: .NET 8 SDK i besplatan API ključ za LLM sa OpenAI-kompatibilnim API-jem (podrazumevano Groq).

```bash
# PowerShell: $env:LLM_API_KEY="..."   |   bash: export LLM_API_KEY=...
dotnet run --project src/App
dotnet test
```

Opcione promenljive: `LLM_BASE_URL`, `LLM_MODEL`, `LLM_JSON_MODE=false` (za provajdere koji ne podržavaju JSON mode).

## Kako radi

1. <Ulaz: odakle dolaze podaci>
2. **Pravila u kodu:** <šta se proverava deterministički i zašto>
3. **AI odluka:** <šta odlučuje model i zašto je tu potreban AI>
4. **Validacija i fallback:** <šta se dešava kad je odgovor neispravan ili API nije dostupan>
5. <Izlaz>

## Odluke u dizajnu

- **Podela odgovornosti AI / kod:** <...>
- **Zaštita od prompt injection-a:** korisnički tekst se šalje kao podatak, odvojen od instrukcija, a odluka se validira u kodu.
- **Temperatura 0:** da odluke budu što ponovljivije.
- **Izbor modela:** <...>

## Ograničenja

- <npr. model može pogrešiti u graničnim slučajevima; zato niska `confidence` ide na ručnu proveru>
- <...>

## Šta bih uradio sa više vremena

- <npr. REST API, više testova, evaluacija na većem skupu primera, logovanje odluka za audit>
