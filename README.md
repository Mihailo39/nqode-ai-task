# Expense claim pipeline (nQode practical assignment)

A C# (.NET 8) console app that goes through `claims.csv`, reads each PDF from `documents/`, and for every claim decides the category, the amount in EUR and the decision (`APPROVED`, `REJECTED`, `MANUAL_REVIEW`), with a short reasoning. The output is `results.csv`.

The main idea: **the AI reads the document and the claim and tells me the facts, and the code applies the policy to those facts.** I didn't want the model to decide on its own whether 95 EUR is over the 80 EUR limit, because code does that 100% correctly every time, and it can be unit tested. The AI is used where it is actually needed: understanding what is on the receipt and whether it matches what the employee wrote.

## How to run

You need the .NET 8 SDK and a Gemini API key (free, from aistudio.google.com/api-keys).

```powershell
# API key, only as an environment variable (never in the repo)
$env:LLM_API_KEY="your_key"
$env:LLM_MODEL="gemini-flash-lite-latest"   # default, can be omitted

# from the repository root (where claims.csv, documents/ and policy.md are)
dotnet run --project src/App                  # writes results.csv
dotnet run --project src/App -- ping          # checks that the AI service works
dotnet test                                   # unit tests for the policy rules
```

Optional settings: `LLM_BASE_URL` (any OpenAI-compatible API, default is Gemini), `LLM_RPM` (requests per minute, default 12), `LLM_JSON_MODE=false` for providers without JSON mode.

A full run of 40 claims takes about 4 minutes, because requests are spaced out on purpose (see rate limits below). `results.csv` from one run is committed.

## Which model and why

**Gemini Flash-Lite (`gemini-flash-lite-latest`) through Gemini's OpenAI-compatible endpoint.**

- It is free and the free tier allows about 15 requests per minute and 500 per day, which is enough for 40 documents and a few reruns. Flash models allow only 20 requests per day, which is not enough.
- The task is reading short, text-based receipts and returning structured JSON, so a small fast model is enough. I don't need a big reasoning model for this.
- Because I use the OpenAI-compatible API, switching to another provider (OpenAI, Azure OpenAI, Groq, a local Ollama) is just changing `LLM_BASE_URL`, `LLM_MODEL` and the key. No code changes.

## How the pipeline gets to a result

```
claims.csv + documents/*.pdf + policy.md
        │
        ▼
1. Read the claim and extract text from the PDF (PdfPig)
        │
        ▼
2. AI: DocumentAnalyzer  ──►  facts as JSON (category, total, alcohol, client, room price per night, ...)
        │                     validated; if invalid, the model gets a hint and tries again
        ▼
3. Code: duplicate check (same text, or same vendor + document number)
        │
        ▼
4. Code: PolicyEngine applies the policy rules in a fixed order  ──►  decision + reasoning
        │
        ▼
results.csv
```

### Step 2: what the AI does

For each claim the model gets the policy (loaded from `policy.md`), the claim description and amount, and the document text. It returns only facts:

| Field | What it means |
|---|---|
| `category` | One of the 7 categories. If there are items from several categories, the one with the largest total. |
| `documentType` | receipt, invoice or credit_note |
| `vendor`, `documentNumber` | Used for duplicate detection |
| `totalEur` | Document total |
| `roomCostPerNightEur` | Only the room price for one night (a hotel bill can also have dinner, parking...) |
| `clientMeal`, `clientName` | For the client meal rule |
| `transportType` | public, taxi or other |
| `containsAlcohol`, `personalExpense` | Rules 5 and 6 |
| `businessPurposeClear` | Rule 7 ("misc", "Expenses", "Item 1" are not clear) |
| `consistencyIssue` | When the claim doesn't match the document. For example, a claim for a "Headset for online meetings" where the receipt is a game controller and a video game, or a "business meeting" taxi at 03:10 on a Saturday. |

The model does not return a decision. This way the AI part is only "understanding the document", and it is easy to see where a wrong result came from: either the model read the facts wrong, or the rule is wrong.

### Step 4: rule order in `PolicyEngine`

The first rule that matches decides:

1. **Credit note** (negative amount) → `MANUAL_REVIEW`: check which purchase it refunds (rule 10)
2. **Duplicate** → `MANUAL_REVIEW` for every copy, with the other claim IDs listed (rule 9)
3. **Claim amount ≠ document total** → `MANUAL_REVIEW` (rule 8)
4. **Personal expense** → `REJECTED` (rule 6)
5. **Alcohol** → `REJECTED` (rule 5)
6. **Claim doesn't match the document** → `MANUAL_REVIEW`, with what to check
7. **Business purpose not clear** → `MANUAL_REVIEW` (rule 7)
8. **Category rules:** meal 30 / client meal 80 EUR with the client's name, public transport always, taxi only for business, accommodation 120 EUR per night, equipment/software/services up to and including 200 EUR, otherwise `MANUAL_REVIEW`

Every `MANUAL_REVIEW` reasoning says what the reviewer should check.

### Interpretations I had to make

The policy doesn't say everything, so these are my decisions:

- **Alcohol on the receipt → the whole claim is rejected**, not just the alcohol part. The employee can resubmit without it. Partial reimbursement would need a different output format.
- **Amount mismatch → manual review, not rejection.** It can be a typo or a wrong attachment, so a person should check.
- **Accommodation limit is checked on the room price per night**, not on the whole bill. A hotel bill with a 110 EUR room plus dinner and parking is approved.
- **Category `other` → manual review**, because the policy has no rule for it.
- **Duplicates: all copies go to manual review**, because the code can't know which one is the "real" claim.
- **Client meal without a client name → manual review** (ask for the name) instead of rejection.

### Reliability

- **Rate limits:** `LlmClient` spaces requests out to at most 12 per minute (under the ~15 limit), so the run normally doesn't hit 429 at all.
- **Temporary errors (429, 503, timeout):** up to 5 attempts, with longer waits (15s, 30s, ...). Permanent errors (wrong key, wrong model, 400/401/403/404) are not retried, because retrying doesn't help.
- **Invalid AI answer** (e.g. a category not in the list): the model gets the exact error back as a hint and tries again, up to 3 times.
- **If the AI still fails, or a PDF can't be read**, that claim goes to `MANUAL_REVIEW` with the reason. The run doesn't crash and the other claims are processed normally.
- **Prompt injection:** claim and document text are sent inside `<claim>` / `<document>` tags, marked as data. The model also never makes the final decision, so text on a receipt can't "approve" anything.

### Results from the committed run

- 22 approved, 5 rejected, 13 manual review.
- Gemini returned 503 (high demand) several times during the run. The pipeline waited and retried each time, and all 40 claims were processed.
- In the first run, claim #33 (taxi on Saturday at 03:10 for a "business meeting") was approved, because the model didn't check the time of the ride. I added an explicit instruction to the prompt to check the date and time of taxi rides, and in the committed run it goes to manual review, while the normal workday taxi (#20) is still approved. This is the kind of case a regression set (see the bonus section) should contain.

## Project structure

```
claims.csv, documents/, policy.md     input
results.csv                           output from one run
src/App/
  Program.cs                          entry point
  Claims/
    ClaimModels.cs                    Claim, DocumentFacts (+ validation), ClaimResult
    ClaimsCsv.cs                      reading claims.csv, writing results.csv
    PdfText.cs                        PDF → text (PdfPig)
    DocumentAnalyzer.cs               prompt + AI call + retry with hint
    PolicyEngine.cs                   policy rules (deterministic)
    ClaimPipeline.cs                  the whole flow + duplicate detection
  Llm/                                OpenAI-compatible client (rate limiting, retry, JSON)
tests/App.Tests/PolicyEngineTests.cs  unit tests for the rules
```

**A note on preparation:** I prepared the `Llm/` client (HTTP call, JSON parsing, retry) before the test as general infrastructure. I also used an AI assistant during the implementation, which the instructions allow. The design (AI for facts, code for rules) and the interpretations above are mine.

## What I would improve with more time

- **Send the PDF directly to the model** (Gemini supports PDF input) instead of extracting text. That would also work for scanned receipts, where text extraction gives nothing.
- **Partial reimbursement**, e.g. approve the meal but not the alcohol, with an `approved_amount` column.
- **Check line items in code too**: sum the items and compare with the total, instead of trusting only the model.
- **Better duplicate detection** for the same receipt photographed or scanned twice (different text, same vendor, date and amount).
- **Process in parallel** within the rate limit, and cache AI answers per document hash, so reruns don't spend requests.
- **Logging and audit**: save the raw AI facts next to each decision, with the prompt and model version.

## Bonus: protecting against regressions

When the prompt or the model changes, the rules don't change, so the risk is in the AI facts. I would protect it like this:

1. **Golden set:** for these 40 documents (and new tricky ones over time), save the expected facts and the expected decision, checked once by a person.
2. **Evaluation command** (e.g. `dotnet run -- eval`) that runs the pipeline on the golden set and compares field by field: category, total, alcohol, purpose... and the final decision. It reports accuracy per field and lists every difference.
3. **Threshold in CI:** a change to the prompt or model can be merged only if accuracy doesn't drop (e.g. decisions ≥ 95% and no new wrong `APPROVED`, because wrongly approving money is worse than an extra manual review).
4. **Unit tests for the rules** (already in `PolicyEngineTests`) stay separate. They catch rule bugs without calling the AI at all.
5. **Pin the model version** in production instead of `-latest`, so the model doesn't change without the eval running first.