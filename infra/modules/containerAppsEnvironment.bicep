// infra/modules/containerAppsEnvironment.bicep
@description('Name of the Consumption-only Container Apps environment.')
param name string

param location string

@description('Log Analytics workspace that receives the console output of every app and job.')
param logAnalyticsWorkspaceName string

resource workspace 'Microsoft.OperationalInsights/workspaces@2025-02-01' existing = {
  name: logAnalyticsWorkspaceName
}

resource environment 'Microsoft.App/managedEnvironments@2025-01-01' = {
  name: name
  location: location
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: workspace.properties.customerId
        sharedKey: workspace.listKeys().primarySharedKey
      }
    }
  }
}

output id string = environment.id

output defaultDomain string = environment.properties.defaultDomain
