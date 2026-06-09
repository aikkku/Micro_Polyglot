# Multilingual Agent Empowerment Copilot

This agent is built for the **Enterprise Agents League Hackathon**. It empowers internal support staff by acting as a real-time bridge for multilingual customer inquiries, leveraging the power of C#, Azure OpenAI, and Microsoft IQ.

## 🚀 The Problem
International students and customers often struggle to receive support in their native language (e.g., Uzbek), leading to communication barriers and delayed resolutions in critical enterprise workflows like billing and admissions.

## 💡 The Solution
A "Multilingual Support Agent" that:
- **Translates & Analyzes:** Automatically translates incoming tickets and assesses sentiment.
- **Grounds in Knowledge:** Uses **Microsoft IQ (Foundry/Work IQ)** to retrieve cited, factual answers based on internal university policies.
- **Takes Action:** Uses **MCP (Model Context Protocol)** to suggest and execute actions in the billing database.

## 🛠️ Tech Stack
- **Language:** C# (.NET 8)
- **Framework:** Microsoft 365 Agents Toolkit (ATK)
- **AI/LLM:** Azure OpenAI (gpt-4o)
- **Intelligence Layer:** Microsoft IQ
- **Integration:** MCP Server (Model Context Protocol)

## 🔐 Security Notice
This project follows strict enterprise security standards. All sensitive credentials are handled via environment variables and are **not** committed to this repository.

## 🚀 How to Run
1. Clone this repository.
2. Ensure you have the [.NET 8 SDK](https://dotnet.microsoft.com/) installed.
3. Create an `appsettings.Development.json` file with your `AZURE_OPENAI_ENDPOINT` and `AZURE_OPENAI_API_KEY`.
4. Run the project: `dotnet run`.