using System;

namespace MongoRepository;

[AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
public sealed class ConcurrencyVersionAttribute : Attribute { }
