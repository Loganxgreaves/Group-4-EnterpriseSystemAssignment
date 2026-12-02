# Writing standards for this repository

Purpose: make every document in this repository the same shape, so a reader who has read one can navigate any
other, and so the Word document can cite a recognised standard instead of asserting house style.

**Status.** We follow the *structure* described in the standards below. We do **not** claim conformance or
certification against any of them — that would require audits we have not had. Say "structured after", not
"compliant with".

## 1. Which standard governs which document

| Document | Standard to structure it after | What we take from it |
|---|---|---|
| `docs/architecture.md` | ISO/IEC/IEEE 42010:2022, *Architecture description* | Stakeholders, concerns, viewpoints and views; every view states what concern it answers; decisions carry a rationale (our ADRs) |
| Requirement statements and §15 traceability | ISO/IEC/IEEE 29148:2018, *Requirements engineering* | One requirement per row, unique identifier, "shall" phrasing, and a trace back to a source and forward to evidence |
| Any deliverable document (`architecture.md`, this file, the Word document) | ISO/IEC/IEEE 15289:2019, *Content of life-cycle information items* | Every document declares its purpose, audience, scope and status before its content |
| Test description and the evidence narrative | ISO/IEC/IEEE 29119-3:2021, *Test documentation* | Test case = identifier, preconditions, input, expected result, actual result; a test report states what was and was not covered |
| All prose, including this file | ISO 24495-1:2023, *Plain language* | Write for a named reader; one idea per paragraph; prefer the concrete noun and the active verb |
| Terminology and dates | ISO/IEC/IEEE 24765:2017, *Vocabulary*; ISO 8601-1:2019, *Date and time* | One definition per term, used identically everywhere; `2026-12-03T15:00Z` rather than "3rd Dec at 3" |
| `team-plan.md` §11 risk register | ISO 31000:2018, *Risk management* | Risk = consequence × likelihood, each with a named owner and a stated treatment |

## 2. House rules (the style sheet)

These are the rules a reader will notice. They exist because the documents drifted, not because ISO says so.

**Structure**

- Every document opens with **purpose, audience, scope, status** — four lines, no preamble. (15289)
- Maximum three heading levels. Sentence case. No heading that is a question.
- Numbered sections, referenced as `§15`, never "the section above". Cross-references survive edits; positions do not.

**Paragraphs**

- One claim per paragraph, and the first sentence carries it. If the first sentence is "There are several
  things to consider", delete it and start with the thing.
- Tables for mappings and comparisons; prose for reasoning. A bullet list of more than seven items should be a
  table, or should be cut.
- Active voice, present tense for what the system does now, past tense for decisions already taken. "The router
  rejects a cross-meter publish", not "cross-meter publishes are rejected by the router".
- No sentence over 25 words. If it needs a semicolon, it is two sentences.

**Claims**

- Every behavioural claim names the file and the test that proves it, or is labelled a gap. A claim with
  neither is a rumour. (§15 is the model.)
- Numbers carry units with a space: `12.5 kWh`, `763.61p`, `28.5p/kWh`.
- Money is pence to two decimals; currency stated once per document.
- Dates are ISO 8601 in prose and in code; `UTC` named explicitly when it matters.

**Terminology — use these words, and only these**

| Term | Means | Does not mean |
|---|---|---|
| meter | one simulated device, identified by `MTR-` + four digits | the client, the dashboard, or the process |
| reading | one `ReadingSubmit`: sequence, register, instantaneous watts, timestamp | the bill, the outcome, or the session |
| register | the cumulative kWh value carried in a reading | the sequence number |
| bill | the priced result of two readings | the payload (that is `BillPayload`) |
| band | one tariff band on a bill, with a window and a rate | a severity level |
| alert | a `GridAlertPayload` on `grid/alerts` | an error payload |
| error | an `ErrorPayload` on a meter's own error topic | an exception, or a log line |
| session | one authenticated broker connection for one meter | a meter, or a runner |
| retained | an MQTT flag meaning the broker keeps the last message on a topic | stored in the database |

**Requirements and evidence**

- Requirement identifiers are `R-01` … `R-19`, matching the rows of `architecture.md` §15. The Word document
  and the video use the same identifiers, so a marker can cross-reference without searching.
- "Implemented" means there is code and a test. "Demonstrated" means there is a recording, and the row says
  why a test was impractical. "Gap" means neither, and the row says what would close it.

## 3. References

The APA 7th edition reference list lives in [`references.md`](references.md), so there is one list to paste into
the Word document and one list to cite from here. That file also records which document cites which standard,
and the checks to run before submitting (edition years, catalogue numbers, DOIs, hanging indent).

**In-text citation.** First mention gives the full name and abbreviation, then the abbreviation with the year:

> The architecture description is organised around stakeholders, concerns and viewpoints (International
> Organization for Standardization [ISO], 2022a).

> Each requirement carries an identifier and a trace to evidence (ISO, 2018b).

**Before submitting:** confirm each standard's edition year and catalogue number against the ISO catalogue or
the library's copy, and add the DOI if one is listed. The full list, the citations and the pre-submission
checks are in [`references.md`](references.md).

## 4. What this changes in practice

- `architecture.md` gains a four-line header (purpose, audience, scope, status) and states, per view, which
  concern it answers. No content is thrown away.
- `§15` rows are identified as `R-01` … `R-19`; the Word document and the video quote the same IDs.
- The Word document gets the references above, plus the statement that we followed structure, not conformance.
- Prose gets shorter. The standards are cited to justify the house rules, not to decorate the document.
