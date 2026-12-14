# DocumentWatermark.Text — Unit (FE-07, DOC)

Description: The line a meeting document is stamped with: who took it and when, in Vietnam time.

Precondition: None: a pure function.

## DocumentWatermark.Text

Layer: Domain · `backend/TrustCabinet.Domain/Documents/DocumentWatermark.cs:12`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC001 | None. | name: "Nguyễn Văn An"; email: "an@trustcabinet.local"; at: 2026-12-10T02:15:00Z. | Return: Return "Nguyễn Văn An · an@trustcabinet.local · 09:15 10/12/2026".<br>Exception: N/A<br>Log Message: N/A | Normal | UC-35b · BR-157 |
| UTC002 | None. | name: "  Nguyễn Văn An "; email: " an@trustcabinet.local  "; at: 2026-12-10T02:15:00Z. | Return: Return "Nguyễn Văn An · an@trustcabinet.local · 09:15 10/12/2026": surrounding spaces are trimmed.<br>Exception: N/A<br>Log Message: N/A | Boundary | UC-35b · BR-157 |
| UTC003 | None. | name: "Nguyễn Văn An"; email: "an@trustcabinet.local"; at: 2026-12-10T17:30:00Z. | Return: Return "Nguyễn Văn An · an@trustcabinet.local · 00:30 11/12/2026": the date is Vietnam's, already the next day.<br>Exception: N/A<br>Log Message: N/A | Boundary | UC-35b · BR-157 |
