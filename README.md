# 🟢 Microsoft Graph Event-Driven Architecture (Featuring Shrek!)

An end-to-end, serverless event-driven system that connects a Microsoft 365 Exchange Inbox to a desktop WPF application in real-time. 

When an email containing a `.json` attachment arrives in the monitored inbox, Microsoft Graph instantly fires a webhook to an Azure Function. The cloud function securely downloads the attachment, parses the data, and broadcasts it down a real-time SignalR WebSocket to a Caliburn.Micro WPF desktop client, triggering a custom UI event (and a dancing Shrek!).



## 🏗️ Architecture Stack
* **Cloud Provider:** Microsoft Azure
* **Backend:** .NET 8 Isolated Worker Azure Function
* **Real-Time Messaging:** Azure SignalR Service
* **Microsoft API:** Microsoft Graph API v5 (Webhooks & Mail)
* **Desktop Client:** WPF (Windows Presentation Foundation)
* **Architecture Pattern:** MVVM (Model-View-ViewModel) using Caliburn.Micro

---

## 🚀 How to Run This Project Locally

Because this project connects to real cloud infrastructure, the sensitive API keys and connection strings have been kept out of source control. To run this on your own machine, you will need to provide your own Azure and Microsoft Graph credentials using the provided template files.

### Prerequisites
1. **.NET 8 SDK** installed on your machine.
2. **Visual Studio 2022** (Recommended).
3. An **Azure SignalR Service** resource (configured in *Serverless* mode).
4. A **Microsoft Entra ID (Azure AD)** App Registration with Graph API `Mail.Read` permissions.

### Step 1: Clone the Repository
Clone this monorepo to your local machine:

```bash
git clone [https://github.com/MKSNJOVU/GraphWebHook-to-WPF.git](https://github.com/MKSNJOVU/GraphWebHook-to-WPF.git)
```

Step 2: Configure the Azure Function (Backend)
Navigate to the Azure Function project folder.

Locate the file named local.settings.sample.json.

Rename this file to local.settings.json (This file is git-ignored to protect your secrets).

Open the file and replace the placeholder values with your actual cloud keys:

AzureSignalRConnectionString: Your Azure SignalR connection string.

GraphTenantId: Your Microsoft Entra Directory (Tenant) ID.

GraphClientId: Your Microsoft Entra Application (Client) ID.

GraphClientSecret: Your Microsoft Entra Client Secret.

Step 3: Configure the WPF App (Frontend)
Navigate to the WPF project folder.

Locate the file named .env.sample.

Rename this file to .env (Also git-ignored).

Open the file and replace the placeholder URL with your local Azure Function URL (e.g., http://localhost:7071/api).

Important: Ensure the .env file properties in Visual Studio are set to "Copy to Output Directory: Copy if newer".

🎮 Usage Instructions
Start the Backend: Open the solution in Visual Studio, right-click the Azure Function project, and select Debug > Start New Instance. Wait for the local endpoints to initialize.

Start the Frontend: Right-click the WPF project and select Debug > Start New Instance. The UI should launch and display: "Waiting for webhooks..."

Activate the Subscription: In a web browser or Postman, ping your local CreateSubscription endpoint to tell Microsoft Graph to start watching the inbox.

Trigger the Event: Send an email to the monitored inbox with a .json file attached.

Watch the Magic: Within seconds, the WPF app will catch the WebSocket signal, download the JSON, populate the UI, and summon Shrek!

⚠️ Known Quirks
Kestrel Async Enforcement: This project uses purely asynchronous HttpResponseData and WriteAsync operations to bypass Kestrel's strict synchronous I/O bans in .NET 8.

SignalR Output Binding: The backend explicitly returns a SignalRMessageAction[] to prevent premature object disposal by the ASP.NET Core pipeline.


***

### How to use this:
1. Copy the text block above (everything inside the markdown backticks).
2. Make sure you change the `YOUR_USERNAME/YOUR_REPO_NAME` link in "Step 1" to your actual GitHub URL!
3. Paste it into the README editor on your GitHub repo page and hit **Commit changes**.
