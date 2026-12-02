namespace Logic.Models.DatabaseModels {
    public class DatabaseSettings {
        public required string ConnectionString { get; set; }

        public required string DatabaseName { get; set; }

        public required string CollectionName { get; set; }

         public RabbitMqSettings RabbitMQ { get; set; } = new RabbitMqSettings();

          public InfluxDBSettings InfluxDB { get; set; } = new InfluxDBSettings();


          public class RabbitMqSettings
    {
        public string HostName { get; set; } = "localhost";
    }
    
        public class InfluxDBSettings
    {
        public string Url { get; set; } = "http://localhost:8086";
        public string Token { get; set; } = "";
        public string Org { get; set; } = "";
        public string Bucket { get; set; } = "";
    }
    }



}
