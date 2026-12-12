// infra/modules/rabbitMq.bicep
// The broker runs without a volume: messages still queued when its container restarts do not
// survive the restart. The exchange and queues are declared again by the API on reconnect.
@description('Container app name; the API reaches the broker at this host name inside the environment.')
param name string

param location string

param environmentId string

param userName string

@secure()
param password string

resource rabbitMq 'Microsoft.App/containerApps@2025-01-01' = {
  name: name
  location: location
  properties: {
    environmentId: environmentId
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: false
        transport: 'tcp'
        targetPort: 5672
        exposedPort: 5672
      }
      secrets: [
        {
          name: 'rabbitmq-password'
          value: password
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'rabbitmq'
          image: 'docker.io/library/rabbitmq:4-management-alpine'
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: [
            {
              name: 'RABBITMQ_DEFAULT_USER'
              value: userName
            }
            {
              name: 'RABBITMQ_DEFAULT_PASS'
              secretRef: 'rabbitmq-password'
            }
          ]
        }
      ]
      scale: {
        minReplicas: 1
        maxReplicas: 1
      }
    }
  }
}

output name string = rabbitMq.name
