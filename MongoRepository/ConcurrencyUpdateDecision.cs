namespace MongoRepository;

public enum ConcurrencyUpdateDecision
{
    NoChangeNeeded = 0,
    UpdateNeeded = 1,
}
