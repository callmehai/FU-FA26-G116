# SummaryWriter.Input — Unit (FE-10, TRANS)

Description: AI draft minutes: the record of what the AI is given.

Precondition: Meeting facts for a draft.

## SummaryWriter.Input

Layer: Application · `backend/TrustCabinet.Application/Summaries/SummaryWriter.cs:120`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC001 | Meeting "Họp quý 3" with 2 agenda items (1 with a conclusion), 12 transcript lines by 3 speakers from 09:00 to 10:05, 1 document, 1 vote; two calls made. | facts: those meeting facts. | Return: Input with the rules, facts {title, 2 items, 1 concluded, 12 lines, 3 speakers, first 09:00, last 10:05, documents, votes, hand-out lines} and the two calls in order with step, prompt and answer word for word.<br>Exception: N/A<br>Log Message: N/A | Normal | UC-58 · ADR-0109 |
| UTC002 | Meeting facts with no transcript line. | facts: no lines. | Return: Input with 0 lines, no speaker and no first/last time.<br>Exception: N/A<br>Log Message: N/A | Boundary | UC-58 · ADR-0109 |
