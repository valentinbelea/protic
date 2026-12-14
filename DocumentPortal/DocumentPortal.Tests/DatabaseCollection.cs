namespace DocumentPortal.Tests
{
    [CollectionDefinition(Name)]
    public class DatabaseCollection : ICollectionFixture<TestDatabase>
    {
        public const string Name = "Database";
    }
}
