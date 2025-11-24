# EG Flow POC

## Prerequisites

- Visual Studio 2022 or Visual Studio Code
- Azurite - Azure Storage Explorer

## Steps

### 1. Clone the Repository
```bash
git clone https://github.com/YOUR-USERNAME/EG-Flow-POC.git
cd EG-Flow-POC
```

### 2. Restore Dependencies
```bash
dotnet restore
```

### 3. Configure User Secrets

The project uses .NET User Secrets for sensitive configuration. Set up the required secrets.

### 4. Start Azurite

Start the Azurite emulator.

### 5. Run the Application
```bash
dotnet run --project EGFlow.POC.AppHost
```
