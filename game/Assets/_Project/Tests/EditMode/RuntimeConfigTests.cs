using NUnit.Framework;

namespace HexFall.UI.Tests
{
    public class RuntimeConfigTests
    {
        private const string Full =
            "{\"environment\":\"dev\",\"region\":\"us-east-1\",\"apiBaseUrl\":\"https://api.example.com\","
            + "\"realtimeUrl\":\"wss://rt.example.com\",\"cognito\":{\"userPoolId\":\"us-east-1_AbC123\",\"clientId\":\"client123\"}}";

        [Test]
        public void ParsesEveryDeployedKey()
        {
            var config = RuntimeConfig.Parse(Full);
            Assert.AreEqual("dev", config.Environment);
            Assert.AreEqual("us-east-1", config.Region);
            Assert.AreEqual("https://api.example.com", config.ApiBaseUrl);
            Assert.AreEqual("wss://rt.example.com", config.RealtimeUrl);
            Assert.AreEqual("us-east-1_AbC123", config.CognitoUserPoolId);
            Assert.AreEqual("client123", config.CognitoClientId);
            Assert.IsTrue(config.HasCognito);
        }

        [TestCase("{\"region\":\"\",\"cognito\":{\"userPoolId\":\"p\",\"clientId\":\"c\"}}")]
        [TestCase("{\"region\":\"us-east-1\",\"cognito\":{\"userPoolId\":\"\",\"clientId\":\"c\"}}")]
        [TestCase("{\"region\":\"us-east-1\",\"cognito\":{\"userPoolId\":\"p\",\"clientId\":\"\"}}")]
        [TestCase("{\"region\":\"us-east-1\"}")]
        [TestCase("{\"region\":\"us-east-1\",\"cognito\":{\"userPoolId\":\"  \",\"clientId\":\"c\"}}")]
        public void HasCognitoNeedsRegionPoolAndClient(string json)
        {
            Assert.IsFalse(RuntimeConfig.Parse(json).HasCognito);
        }

        [Test]
        public void DeployedDefaultsWithEmptyStringsHaveNoCognito()
        {
            var config = RuntimeConfig.Parse(
                "{\"environment\":\"\",\"region\":\"\",\"apiBaseUrl\":\"\",\"realtimeUrl\":\"\",\"cognito\":{\"userPoolId\":\"\",\"clientId\":\"\"}}");
            Assert.IsFalse(config.HasCognito);
            Assert.AreEqual("", config.Region);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("<html>404 not found</html>")]
        [TestCase("{not json")]
        public void MissingOrInvalidJsonGivesEmptyConfig(string json)
        {
            var config = RuntimeConfig.Parse(json);
            Assert.IsFalse(config.HasCognito);
            Assert.AreEqual("", config.Region);
            Assert.AreEqual("", config.CognitoClientId);
            Assert.AreEqual("", config.CognitoUserPoolId);
        }

        [Test]
        public void EmptyConfigHasNoCognito()
        {
            Assert.IsFalse(RuntimeConfig.Empty.HasCognito);
        }

        [TestCase("https://d1.cloudfront.net/index.html", "https://d1.cloudfront.net/config.json")]
        [TestCase("https://d1.cloudfront.net/", "https://d1.cloudfront.net/config.json")]
        [TestCase("https://d1.cloudfront.net", "https://d1.cloudfront.net/config.json")]
        [TestCase("https://d1.cloudfront.net/game/index.html?x=1#top", "https://d1.cloudfront.net/game/config.json")]
        [TestCase("https://d1.cloudfront.net/?a=b/c", "https://d1.cloudfront.net/config.json")]
        [TestCase("http://localhost:8080/index.html", "http://localhost:8080/config.json")]
        [TestCase("", "config.json")]
        [TestCase(null, "config.json")]
        public void ConfigUrlSitsNextToThePage(string pageUrl, string expected)
        {
            Assert.AreEqual(expected, RuntimeConfig.UrlFor(pageUrl));
        }

        [Test]
        public void ValuesAreTrimmed()
        {
            var config = RuntimeConfig.Parse(
                "{\"region\":\" us-east-1 \",\"cognito\":{\"userPoolId\":\" p \",\"clientId\":\" c \"}}");
            Assert.AreEqual("us-east-1", config.Region);
            Assert.AreEqual("c", config.CognitoClientId);
            Assert.IsTrue(config.HasCognito);
        }

        [Test]
        public void MatchServerComesFromTheConfig()
        {
            var config = RuntimeConfig.Parse("{\"matchServer\":{\"address\":\" 192.168.1.20 \",\"port\":9000}}");
            Assert.AreEqual("192.168.1.20", config.MatchServerAddress);
            Assert.AreEqual(9000, config.MatchServerPort);
        }

        [TestCase("{\"region\":\"us-east-1\"}")]
        [TestCase("{\"matchServer\":{}}")]
        [TestCase("{\"matchServer\":{\"address\":\"\",\"port\":0}}")]
        [TestCase("not json")]
        public void MissingMatchServerFallsBackToLocalDefaults(string json)
        {
            var config = RuntimeConfig.Parse(json);
            Assert.AreEqual("127.0.0.1", config.MatchServerAddress);
            Assert.AreEqual(7777, config.MatchServerPort);
        }

        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(65536)]
        public void OutOfRangePortFallsBackToTheDefault(int port)
        {
            var config = RuntimeConfig.Parse("{\"matchServer\":{\"address\":\"10.0.0.5\",\"port\":" + port + "}}");
            Assert.AreEqual("10.0.0.5", config.MatchServerAddress);
            Assert.AreEqual(7777, config.MatchServerPort);
        }

        [Test]
        public void MatchServerCanBeSecureWithAPath()
        {
            var config = RuntimeConfig.Parse(
                "{\"matchServer\":{\"address\":\"d1.cloudfront.net\",\"port\":443,\"secure\":true,\"path\":\" /match \"}}");
            Assert.AreEqual("d1.cloudfront.net", config.MatchServerAddress);
            Assert.AreEqual(443, config.MatchServerPort);
            Assert.IsTrue(config.MatchServerSecure);
            Assert.AreEqual("/match", config.MatchServerPath);
        }

        [TestCase("{\"matchServer\":{\"address\":\"10.0.0.5\",\"port\":7777}}")]
        [TestCase("{\"matchServer\":{}}")]
        [TestCase("{\"region\":\"us-east-1\"}")]
        [TestCase("not json")]
        public void AnOlderMatchServerIsPlainWithTheRootPath(string json)
        {
            var config = RuntimeConfig.Parse(json);
            Assert.IsFalse(config.MatchServerSecure);
            Assert.AreEqual("/", config.MatchServerPath);
        }

        [TestCase("match")]
        [TestCase("")]
        [TestCase("/a b")]
        [TestCase("/a?x=1")]
        public void AnInvalidMatchServerPathFallsBackToTheRoot(string path)
        {
            var config = RuntimeConfig.Parse("{\"matchServer\":{\"address\":\"10.0.0.5\",\"path\":\"" + path + "\"}}");
            Assert.AreEqual("/", config.MatchServerPath);
        }

        [Test]
        public void EmptyConfigUsesTheLocalMatchServer()
        {
            Assert.AreEqual("127.0.0.1", RuntimeConfig.Empty.MatchServerAddress);
            Assert.AreEqual(7777, RuntimeConfig.Empty.MatchServerPort);
            Assert.IsFalse(RuntimeConfig.Empty.MatchServerSecure);
            Assert.AreEqual("/", RuntimeConfig.Empty.MatchServerPath);
        }

        [Test]
        public void LocalConfigSitsNextToTheDataFolderParent()
        {
            var path = RuntimeConfig.LocalPathFor(System.IO.Path.Combine("C:", "Games", "HexFall", "HexFall_Data"));
            Assert.AreEqual(System.IO.Path.Combine("C:", "Games", "HexFall", "config.json"), path);
        }

        [Test]
        public void LocalConfigPathIsTheProjectRootInTheEditor()
        {
            var path = RuntimeConfig.LocalPathFor(System.IO.Path.Combine("D:", "Proyectos", "HexFall", "game", "Assets"));
            Assert.AreEqual(System.IO.Path.Combine("D:", "Proyectos", "HexFall", "game", "config.json"), path);
        }

        [TestCase(null)]
        [TestCase("")]
        public void NoDataPathMeansNoLocalConfig(string dataPath)
        {
            Assert.IsNull(RuntimeConfig.LocalPathFor(dataPath));
        }
    }
}
