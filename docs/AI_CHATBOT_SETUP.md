# U&I Smart CFS — Chatbot setup (phase 1)

## Scope

The first chatbot release provides authenticated Vietnamese CFS/LCL operational conversation through the local Ollama HTTP API. It is a general operational assistant only. It does **not** query live warehouse records, inventory balances, shipments, invoices, or alerts yet. Do not use its answers as authoritative stock figures or as approval for operational actions.

## 1. Install and start Ollama

Install Ollama for Windows from https://ollama.com/download.

Open PowerShell and download a small starter model:

```powershell
ollama pull qwen2.5:3b
```

Confirm that the model is available:

```powershell
ollama list
```

Ollama normally exposes its local API at `http://localhost:11434`. Keep Ollama running while using the chatbot.

## 2. Configure the API

From the repository root:

```powershell
dotnet user-secrets set "AI:Ollama:BaseUrl" "http://localhost:11434" --project src/UI.SmartCFS.API
dotnet user-secrets set "AI:Ollama:Model" "qwen2.5:3b" --project src/UI.SmartCFS.API
```

Do not commit local secrets or expose API keys/passwords in source control.

## 3. Run the application

Terminal 1 — backend:

```powershell
dotnet run --project src/UI.SmartCFS.API
```

Terminal 2 — frontend:

```powershell
cd frontend/ui-smart-cfs
npm run dev
```

Sign in with an account in ADMIN, MANAGER, or STAFF role, then open **Trợ lý AI** from the left navigation.

## 4. Troubleshooting

- If the API reports that `AI:Ollama:BaseUrl` is missing, repeat step 2 and restart the backend.
- If Ollama returns a connection error, confirm Ollama is running and that `http://localhost:11434` is reachable.
- If the model is missing, run `ollama pull qwen2.5:3b`.
- If the browser receives 502, inspect the backend terminal for the Ollama error.

## Next phase

Add permission-aware retrieval services that query actual MySQL warehouse data and pass only the minimum authorized context to the model. Keep read-only questions separate from any workflow that changes inventory or operational records; require explicit human confirmation for writes.
