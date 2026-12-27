using Microsoft.AspNetCore.Components.Forms;

namespace TestDeIa.Client.Components.DesignSystem;

// Preserve Blazor's EditContext, validation, parsing and field identifiers.
public class EmText : InputText { }
public class EmTextArea : InputTextArea { }
public class EmNumber<TValue> : InputNumber<TValue> { }
public class EmDate<TValue> : InputDate<TValue> { }
public class EmFormSelect<TValue> : InputSelect<TValue> { }
public class EmCheckbox : InputCheckbox { }
public class EmFile : InputFile { }
