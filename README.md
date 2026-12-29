# codiculture.dev

> **Good Code Is a Culture Problem.**

An **ASP.NET Core 8.0** full-stack satirical site for **codiculture.dev** (ready for **SmarterASP.NET** IIS hosting) that mocks Rust, SIMD, modern C++, C, and dependency-free simplicity—and uses the **Hugging Face Inference API** to roast any code you paste and forcibly rewrite it into enterprise-grade **TypeScript** or **Python**.

## Features

- **Live AI Enterprise Code Reformer (`POST /api/enterprise`)**: Paste any fast/clean code (Rust, C++ AVX2/SIMD, C, Go, etc.), pick **TypeScript** or **Python** (the only two approved languages) + an Enterprise Bloat Tier, and get:
  - A scathing corporate roast mocking your language choice
  - A bloated TypeScript or Python enterprise rewrite (Factories, DI, Pydantic/DTOs, Telemetry)
  - Before/After metrics & blocking Staff Engineer PR nitpicks
  - Built-in rate limiting (`15 req/min` per IP) and automatic Offline Enterprise Simulation fallback if `HF_TOKEN` is unset
- **The "Good Code" Hall of Shame**: Filterable anti-pattern dossiers targeting Rust, SIMD, C++, profiling, and single binaries.
- **Obnoxious PR Review Generator**: Copy-pasteable `Changes Requested` reviews across 3 personas.
- **Enterprise Dogma FAQ & ISO-BS-9001 Certification Modal**.

## Local Development

```bash
export HF_TOKEN="hf_your_token_here"
# Optional: override model (default: Qwen/Qwen2.5-Coder-32B-Instruct)
# export HF_MODEL="meta-llama/Llama-3.3-70B-Instruct"

dotnet run
```

## Deploying to SmarterASP.NET

1. Publish a release build:
   ```bash
   dotnet publish -c Release -o ./publish
   ```
2. Upload the contents of `./publish` to your SmarterASP.NET site root (via FTP, Web Deploy, or Git deploy).
3. Configure your Hugging Face token on SmarterASP.NET using **either**:
   - **Recommended**: Add an `appsettings.Production.json` on the server (gitignored) with:
     ```json
     {
       "HuggingFace": {
         "ApiToken": "hf_your_token_here",
         "Model": "Qwen/Qwen2.5-Coder-32B-Instruct"
       }
     }
     ```
   - **Or** uncomment `<environmentVariable name="HF_TOKEN" value="hf_your_token_here" />` in `web.config` on the server (do not commit secrets to Git).
4. Ensure your SmarterASP.NET Application Pool is set to **No Managed Code** (.NET Core 8.0 Hosting Bundle).
