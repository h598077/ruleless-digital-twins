using Implementations.Actuators.Incubator;
using Implementations.Sensors.Incubator;
using Implementations.SimulatedTwinningTargets;
using Logic.FactoryInterface;
using Logic.TTComponentInterfaces;
using Logic.Models.DatabaseModels;
using InfluxDB.Client;
using InfluxDB.Client.Api.Domain;
using InfluxDB.Client.Writes;


namespace SmartNode.Factories {
    public class IncubatorFactory : AbstractFactory, IFactory {
        // Changing the environment variable's value requires restarting Visual Studio before it's visible.
        // private const string HostNameEnvironmentVariableName = "AU_INCUBATOR_RABBITMQ_HOST_NAME";

        public string EnvironmentId => "incubator";

        private static IncubatorAdapter? _incubatorAdapter;

        // Setting from appsettings-incubator.json for rabbitmq host name, default to localhost if not set
         private readonly DatabaseSettings _config;

        public IncubatorFactory(IServiceProvider serviceProvider, DatabaseSettings config)
        : this(Wrapper(serviceProvider, config))
    {
        _config = config;
    }

    private IncubatorFactory(Wrapped w) : base(w.ServiceProvider)
    {
        _config = w.Config;
    }

        private static Wrapped Wrapper(IServiceProvider serviceProvider, DatabaseSettings config){
            // Make sure that we always have the Incubator initialised.
            // Inspired by https://stackoverflow.com/q/12051/60462
            EnsureIncubatorInstance(config);
            return new Wrapped(serviceProvider, config);
        }

        private readonly record struct Wrapped(IServiceProvider ServiceProvider, DatabaseSettings Config);

        protected override IDictionary<string, IActuator> MakeActuatorMap(IServiceProvider serviceProvider) {
            return new Dictionary<string, IActuator> {
                {
                    "http://www.semanticweb.org/vs/ontologies/2025/12/incubator#HeaterActuator",
                    new AmqHeater(_incubatorAdapter)
                },
                {
                    "http://www.semanticweb.org/vs/ontologies/2025/12/incubator#FanActuator",
                    new AmqFan(_incubatorAdapter)
                }
            };
        }

        protected override IDictionary<string, IConfigurableParameter> MakeConfigurableParameterMap(IServiceProvider serviceProvider) {
            return new Dictionary<string, IConfigurableParameter>();
        }

        protected override IDictionary<(string, string), ISensor> MakeSensorMap(IServiceProvider serviceProvider) {
            return new Dictionary<(string, string), ISensor> {
                {
                    ("http://www.semanticweb.org/vs/ontologies/2025/12/incubator#TempSensor",
                    "http://www.semanticweb.org/vs/ontologies/2025/12/incubator#TempProcedure"),
                    new AmqSensor(_incubatorAdapter, "http://www.semanticweb.org/vs/ontologies/2025/12/incubator#TempSensor",
                        "http://www.semanticweb.org/vs/ontologies/2025/12/incubator#TempProcedure",
                        d => d.average_temperature)
                }
            };
        }

        private static void EnsureIncubatorInstance(DatabaseSettings config) {
            // TODO: Might as well directly come from its own section in the ConfigurationSettings.

            // Read from appsettings-incubator.json:
               
                var hostName = config.RabbitMQ.HostName ?? "localhost";
            // var hostName = Environment.GetEnvironmentVariable(HostNameEnvironmentVariableName) ?? "localhost";
            _incubatorAdapter = new IncubatorAdapter(hostName, new CancellationToken());
            Task t = Task.Run(async () =>
    {
        await _incubatorAdapter.Connect();
        await _incubatorAdapter.Setup();

        // Influx config from DatabaseSettings
        var influxCfg = config.InfluxDB;
        if (!string.IsNullOrWhiteSpace(influxCfg.Url) &&
            !string.IsNullOrWhiteSpace(influxCfg.Token) &&
            !string.IsNullOrWhiteSpace(influxCfg.Bucket) &&
            !string.IsNullOrWhiteSpace(influxCfg.Org))
        {
            // Local client
            var influxClient = InfluxDBClientFactory.Create(
                influxCfg.Url,
                influxCfg.Token.ToCharArray());

            _ = Task.Run(async () =>
            {
                var writeApi = influxClient.GetWriteApiAsync();

                while (true)
                {
                    IncubatorFields? data;
                    Monitor.Enter(_incubatorAdapter);
                    data = _incubatorAdapter.Data;
                    Monitor.Exit(_incubatorAdapter);

                    if (data != null)
                    {
                        var avgtemp = data.average_temperature;
                        var t1 = data.t1;
                        var t2 = data.t2;
                        var fanOn = data.fan_on;
                        var heaterOn = data.heater_on;
                        

                        var point = PointData
                            .Measurement("adapter")
                            .Field("avgtemp", avgtemp)
                            .Field("t1", t1)
                            .Field("t2", t2)
                            .Field("fanOn", fanOn)
                            .Field("heaterOn", heaterOn)
                            .Timestamp(DateTime.UtcNow, WritePrecision.Ns);

                        await writeApi.WritePointAsync(
                            point,
                            influxCfg.Bucket,
                            influxCfg.Org);
                    }

                    await Task.Delay(TimeSpan.FromSeconds(5));
                }
            });
        }
    });
            t.Wait();
        }
    }
}
