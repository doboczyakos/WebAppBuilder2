using FluentAssertions;
using WebAppBuilder.Designer.Core.SourceCode.ViewModels;

namespace WebAppBuilder.Designer.Test
{
    [TestFixture]
    public class SourceCodeReaderTests
    {
        [Test]
        public void GivenAViewModelWithDifferentTypeFields_WhenRead_ThenAppropriateFieldsShouldBeReturned()
        {
            var sourceCodeReader = new SourceCodeReader();

            var viewModel = sourceCodeReader.ReadViewModel(1, "ViewModelWithSimpleFields", SourceCodeHelpers.ReadViewModelFile("ViewModelWithSimpleFields.cs"), SourceCodeHelpers.GetResources());

            viewModel.Fields.Length.Should().Be(12);
            viewModel.Fields.Single(f => f.Name == "Name").Type.ControlType.Should().Be(ControlType.TextBox);
            viewModel.Fields.Single(f => f.Name == "Password").Type.ControlType.Should().Be(ControlType.Password);
            viewModel.Fields.Single(f => f.Name == "Password").DefaultLabel.Should().BeNull();
            viewModel.Fields.Single(f => f.Name == "Gender").Type.ControlType.Should().Be(ControlType.DropDownList);
            viewModel.Fields.Single(f => f.Name == "GenderRadio").Type.ControlType.Should().Be(ControlType.RadioButtons);
            viewModel.Fields.Single(f => f.Name == "DateOfBirth").Type.ControlType.Should().Be(ControlType.Date);
            viewModel.Fields.Single(f => f.Name == "ContractStartDateTime").Type.ControlType.Should().Be(ControlType.DateTime);
            viewModel.Fields.Single(f => f.Name == "StartOfTheWorkday").Type.ControlType.Should().Be(ControlType.Time);
            viewModel.Fields.Single(f => f.Name == "DailyWorkingTime").Type.ControlType.Should().Be(ControlType.Duration);
            viewModel.Fields.Single(f => f.Name == "WorkingDaysPerWeek").Type.ControlType.Should().Be(ControlType.NumericTextBox);
            viewModel.Fields.Single(f => f.Name == "WorkingDaysPerWeek").Properties.NumberType.Should().Be(NumberType.UInt);
            viewModel.Fields.Single(f => f.Name == "Integer").Type.ControlType.Should().Be(ControlType.NumericTextBox);
            viewModel.Fields.Single(f => f.Name == "Integer").Properties.NumberType.Should().Be(NumberType.Int);
            viewModel.Fields.Single(f => f.Name == "Salary").Type.ControlType.Should().Be(ControlType.NumericTextBox);
            viewModel.Fields.Single(f => f.Name == "Salary").Properties.NumberType.Should().Be(NumberType.Float);
            viewModel.Fields.Single(f => f.Name == "Comments").Type.ControlType.Should().Be(ControlType.TextArea);
        }

        [Test]
        public void GivenAViewModelWithComplexFieldInFileScopedNamespace_WhenRead_ThenComplexFieldShouldBeReturned()
        {
            var sourceCodeReader = new SourceCodeReader();

            var viewModel = sourceCodeReader.ReadViewModel(1, "ViewModelWithComplexField", SourceCodeHelpers.ReadViewModelFile("ViewModelWithComplexField.cs"), SourceCodeHelpers.GetResources());

            viewModel.Fields.Length.Should().Be(1);
            var complexType = viewModel.Fields.Single(f => f.Name == "Address").Type.ComplexType;
            complexType.Should().NotBeNull();
            viewModel.Fields.Single(f => f.Name == "Address").DefaultLabel.Should().Be("Address");
            complexType!.Fields.Length.Should().Be(4);
            complexType.Fields.Single(f => f.Name == "PostalCode").Type.ControlType.Should().Be(ControlType.TextBox);
            complexType.Fields.Single(f => f.Name == "PostalCode").DefaultLabel.Should().BeNull();
            complexType.Fields.Single(f => f.Name == "City").Type.ControlType.Should().Be(ControlType.TextBox);
            complexType.Fields.Single(f => f.Name == "City").DefaultLabel.Should().BeNull();
            complexType.Fields.Single(f => f.Name == "Street").Type.ControlType.Should().Be(ControlType.TextBox);
            complexType.Fields.Single(f => f.Name == "Street").DefaultLabel.Should().BeNull();
            complexType.Fields.Single(f => f.Name == "HouseNumber").Type.ControlType.Should().Be(ControlType.TextBox);
            complexType.Fields.Single(f => f.Name == "HouseNumber").DefaultLabel.Should().BeNull();
        }

        [Test]
        public void GivenAViewModelWithOperations_WhenRead_ThenAppropriateOperationsShouldBeReturned()
        {
            var sourceCodeReader = new SourceCodeReader();

            var viewModel = sourceCodeReader.ReadViewModel(1, "ViewModelWithOperations", SourceCodeHelpers.ReadViewModelFile("ViewModelWithOperations.cs"), SourceCodeHelpers.GetResources());

            viewModel.Fields.Length.Should().Be(0);
            viewModel.Title.Should().BeNull();
            viewModel.Operations.Length.Should().Be(2);
            viewModel.Operations[0].Name.Should().Be("Save");
            viewModel.Operations[0].Operation.Should().Be(Operation.Save);
            viewModel.Operations[0].DefaultLabel.Should().Be("Save");
            viewModel.Operations[0].ConfirmationMessage.Should().Be("Save?");
            viewModel.Operations[1].Name.Should().Be("Cancel");
            viewModel.Operations[1].Operation.Should().Be(Operation.Cancel);
            viewModel.Operations[1].DefaultLabel.Should().Be("Cancel");
        }
    }
}
