using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;

namespace Boilerplate.Client.Core.Components;

/// <summary>
/// To implement forms where each error is displayed according to the language chosen by the user, you can use the <see cref="DtoResourceTypeAttribute"/>
/// on the corresponding class instead of setting `<see cref="ValidationAttribute.ErrorMessageResourceType" />` on each property. Check out <see cref="SignUpRequestDto.UserName"/> for an example.
/// A property opts out simply by setting it: the DTO's resource type is only injected where <see cref="ValidationAttribute.ErrorMessageResourceType"/> is still null.
/// However, you need to use <see cref="AppDataAnnotationsValidator"/> instead of <see cref="DataAnnotationsValidator"/> in Blazor EditForms for this method to work.
/// Additionally, this provides the `<see cref="DisplayErrors(ResourceValidationException)"/>` method, which assists in displaying dynamic error messages.
/// </summary>
public partial class AppDataAnnotationsValidator : AppComponentBase
{
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_OtherPropertyDisplayName")]
    static extern void SetOtherPropertyDisplayName(CompareAttribute valAttribute, string name);

    private bool disposed;
    private bool focusInvalidField;
    private readonly string markerId = $"validator-{Guid.NewGuid():N}";
    private ValidationMessageStore validationMessageStore = default!;

    [AutoInject] private SnackBarService snackbarService = default!;
    [AutoInject] private IServiceProvider serviceProvider = default!;
    [AutoInject] private IStringLocalizerFactory stringLocalizerFactory = default!;

    [CascadingParameter] public EditContext EditContext { get; set; } = default!;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        if (EditContext is null)
            throw new InvalidOperationException("EditContext is required");

        EditContext.OnFieldChanged += OnFieldChanged;
        EditContext.OnValidationRequested += OnValidationRequested;

        validationMessageStore = new ValidationMessageStore(EditContext);
    }

    // Tells App.focusInvalidField which form it's in.
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "span");
        builder.AddAttribute(1, "id", markerId);
        builder.AddAttribute(2, "hidden", true);
        builder.CloseElement();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (focusInvalidField is false) return;

        focusInvalidField = false;

        await WrapHandled(async () => await JSRuntime.InvokeVoidAsync("App.focusInvalidField", markerId))();
    }

    private void OnFieldChanged(object? sender, FieldChangedEventArgs eventArgs)
    {
        var fieldIdentifier = eventArgs.FieldIdentifier;
        var propertyInfo = fieldIdentifier.Model.GetType().GetProperty(fieldIdentifier.FieldName);
        if (propertyInfo is null) return;

        var propertyValue = propertyInfo.GetValue(fieldIdentifier.Model);
        var propValidationContext = new ValidationContext(fieldIdentifier.Model, serviceProvider, items: null)
        {
            MemberName = propertyInfo.Name
        };
        var results = new List<ValidationResult>();

        var parent = propertyInfo.DeclaringType!;
        var dtoResourceTypeAttr = parent.GetCustomAttribute<DtoResourceTypeAttribute>(inherit: true);
        if (dtoResourceTypeAttr is not null)
        {
            var resourceType = dtoResourceTypeAttr.ResourceType;
            var stringLocalizer = stringLocalizerFactory.Create(resourceType);
            var validationAttributes = propertyInfo.GetCustomAttributes<ValidationAttribute>();
            var displayAttribute = propertyInfo.GetCustomAttribute<DisplayAttribute>();

            displayAttribute?.ResourceType ??= resourceType;

            foreach (var attribute in validationAttributes)
            {
                if (string.IsNullOrWhiteSpace(attribute.ErrorMessage) is false)
                {
                    attribute.ErrorMessageResourceName = attribute.ErrorMessage;
                    attribute.ErrorMessage = null;
                }

                if (string.IsNullOrWhiteSpace(attribute.ErrorMessageResourceName) is false && attribute.ErrorMessageResourceType is null)
                {
                    attribute.ErrorMessageResourceType = resourceType;
                    propValidationContext.DisplayName = stringLocalizer.GetString(displayAttribute?.Name ?? propertyInfo.Name);

                    if (attribute is CompareAttribute compareAttribute)
                    {
                        var otherPropertyInfoDisplayAttribute = (parent.GetProperty(compareAttribute.OtherProperty) ?? throw new InvalidOperationException($"Invalid OtherProperty {compareAttribute.OtherProperty}")).GetCustomAttribute<DisplayAttribute>();
                        otherPropertyInfoDisplayAttribute?.ResourceType ??= resourceType;
                        SetOtherPropertyDisplayName(compareAttribute, stringLocalizer.GetString(otherPropertyInfoDisplayAttribute?.Name ?? compareAttribute.OtherProperty).ToString());
                    }
                }

                var result = attribute.GetValidationResult(propertyValue, propValidationContext);

                if (result is not null)
                {
                    results.Add(result);
                }
            }
        }
        else
        {
            Validator.TryValidateProperty(propertyValue, propValidationContext, results);
        }

        validationMessageStore.Clear(fieldIdentifier);
        foreach (var result in CollectionsMarshal.AsSpan(results))
        {
            validationMessageStore.Add(fieldIdentifier, result.ErrorMessage!);
        }

        EditContext.NotifyValidationStateChanged();
    }

    private void OnValidationRequested(object? sender, ValidationRequestedEventArgs e)
    {
        var modelValidationContext = new ValidationContext(EditContext.Model, serviceProvider, items: null);
        var results = new List<ValidationResult>();

        var objectType = modelValidationContext.ObjectType;
        var objectInstance = modelValidationContext.ObjectInstance;
        var dtoResourceTypeAttr = objectType.GetCustomAttribute<DtoResourceTypeAttribute>(inherit: true);

        validationMessageStore.Clear();
        if (dtoResourceTypeAttr is not null)
        {
            var resourceType = dtoResourceTypeAttr.ResourceType;

            var stringLocalizer = stringLocalizerFactory.Create(resourceType);

            var properties = objectType.GetProperties(BindingFlags.Instance | BindingFlags.Public);

            foreach (var propertyInfo in properties)
            {
                var propValidationContext = new ValidationContext(objectInstance, modelValidationContext, modelValidationContext.Items)
                {
                    MemberName = propertyInfo.Name
                };
                var propertyValue = propertyInfo.GetValue(objectInstance);
                var validationAttributes = propertyInfo.GetCustomAttributes<ValidationAttribute>();
                var displayAttribute = propertyInfo.GetCustomAttribute<DisplayAttribute>();

                displayAttribute?.ResourceType ??= resourceType;

                foreach (var attribute in validationAttributes)
                {
                    if (string.IsNullOrWhiteSpace(attribute.ErrorMessage) is false)
                    {
                        attribute.ErrorMessageResourceName = attribute.ErrorMessage;
                        attribute.ErrorMessage = null;
                    }

                    if (string.IsNullOrWhiteSpace(attribute.ErrorMessageResourceName) is false && attribute.ErrorMessageResourceType is null)
                    {
                        attribute.ErrorMessageResourceType = resourceType;
                        propValidationContext.DisplayName = stringLocalizer.GetString(displayAttribute?.Name ?? propertyInfo.Name);
                        if (attribute is CompareAttribute compareAttribute)
                        {
                            var otherPropertyInfoDisplayAttribute = (properties.FirstOrDefault(p => p.Name == compareAttribute.OtherProperty) ?? throw new InvalidOperationException($"Invalid OtherProperty {compareAttribute.OtherProperty}")).GetCustomAttribute<DisplayAttribute>();
                            otherPropertyInfoDisplayAttribute?.ResourceType ??= resourceType;
                            SetOtherPropertyDisplayName(compareAttribute, stringLocalizer.GetString(otherPropertyInfoDisplayAttribute?.Name ?? compareAttribute.OtherProperty).ToString());
                        }
                    }

                    var result = attribute.GetValidationResult(propertyValue, propValidationContext);

                    if (result is not null)
                    {
                        results.Add(result);
                    }
                }
            }

            if (EditContext.Model is IValidatableObject validatableObject)
            {
                foreach (var item in validatableObject.Validate(modelValidationContext))
                {
                    item.ErrorMessage = stringLocalizer.GetString(item.ErrorMessage!);

                    results.Add(item);
                }
            }
        }
        else
        {
            Validator.TryValidateObject(EditContext.Model, modelValidationContext, results, true);
        }

        validationMessageStore.Clear();
        foreach (var validationResult in results)
        {
            if (validationResult == null) continue;

            var hasMemberNames = false;
            foreach (var memberName in validationResult.MemberNames)
            {
                hasMemberNames = true;
                validationMessageStore.Add(EditContext.Field(memberName), validationResult.ErrorMessage!);
            }

            if (hasMemberNames) continue;

            validationMessageStore.Add(new FieldIdentifier(EditContext.Model, fieldName: string.Empty), validationResult.ErrorMessage!);
        }

        EditContext.NotifyValidationStateChanged();

        RequestFocusOnInvalidField();
    }

    public void DisplayErrors(ResourceValidationException exception)
    {
        foreach (var detail in exception.Payload.Details)
        {
            if (detail.Name is "*")
            {
                snackbarService.Error(string.Join(Environment.NewLine, detail.Errors.Select(e => e.Message)));
                continue;
            }
            foreach (var err in detail.Errors)
            {
                validationMessageStore.Add(EditContext.Field(detail.Name!), err.Message!);
            }
        }

        EditContext.NotifyValidationStateChanged();

        RequestFocusOnInvalidField();
    }

    /// <summary>
    /// For a field that only one of the form's buttons needs, so its DTO can't mark it as required.
    /// </summary>
    public bool Require(string fieldName, string? value, string displayName)
    {
        validationMessageStore.Clear(EditContext.Field(fieldName));

        if (string.IsNullOrWhiteSpace(value) is false) return true;

        DisplayErrors(new((fieldName, [Localizer[nameof(AppStrings.RequiredAttribute_ValidationError), displayName]])));

        return false;
    }

    /// <summary>
    /// Says under a code's own field that the server refused it, and empties the field for the next one.
    /// </summary>
    /// <returns>False when the exception isn't about the code, such as a lost connection, so the code stays typed.</returns>
    public bool DisplayRefusedCode(string fieldName, KnownException exception)
    {
        var message = exception.Key switch
        {
            nameof(AppStrings.InvalidUserCredentials) => Localizer[nameof(AppStrings.InvalidToken)], // Signing in answers a wrong code like a wrong password.
            nameof(AppStrings.InvalidToken) or nameof(AppStrings.ExpiredToken) or nameof(AppStrings.UserLockedOut) => exception.Message,
            _ => null
        };

        if (message is null) return false;

        EmptyCode(fieldName);
        validationMessageStore.Add(EditContext.Field(fieldName), message);
        EditContext.NotifyValidationStateChanged();

        RequestFocusOnInvalidField();

        return true;
    }

    /// <summary>
    /// For a code that is of no use anymore, as a new one was sent.
    /// </summary>
    public void EmptyCode(string fieldName)
    {
        EditContext.Model.GetType().GetProperty(fieldName)!.SetValue(EditContext.Model, null);
        validationMessageStore.Clear(EditContext.Field(fieldName));
        EditContext.NotifyValidationStateChanged();
    }

    /// <summary>
    /// A form that didn't pass takes the user to its first invalid field, which can be off the screen, once the fields have rendered as invalid.
    /// </summary>
    private void RequestFocusOnInvalidField()
    {
        if (EditContext.GetValidationMessages().Any() is false) return;

        focusInvalidField = true;
        StateHasChanged();
    }

    public void ClearErrors()
    {
        validationMessageStore.Clear();
        EditContext.NotifyValidationStateChanged();
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        await base.DisposeAsync(disposing);

        if (disposed || disposing is false) return;

        EditContext?.OnFieldChanged -= OnFieldChanged;
        EditContext?.OnValidationRequested -= OnValidationRequested;

        disposed = true;
    }
}
