using Zerox.Core.Validation;

namespace Zerox.Core.Tests.Validation;

// The rules of a type as a class of the application, reused by every object of that type.
public class DerivedRulesTests
{
    private const string NameMissing = "The name is missing.";

    private record Person(string Name);

    private class PersonRules : ValidationRules<Person>
    {
        public PersonRules() => Add(nameof(Person.Name), NameMissing, person => person.Name.Length > 0);
    }

    [Fact]
    public void Should_ApplyTheRulesOfTheDerivedSet_WhenTheSubjectIsValidated()
    {
        var validator = new Validator<Person>(new Person(""), new PersonRules());

        var valid = validator.Validate();

        valid.Should().BeFalse();
        validator.GetErrors(nameof(Person.Name)).Should().Equal(NameMissing);
    }
}
