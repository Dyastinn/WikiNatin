using System.ComponentModel.DataAnnotations;

namespace WikiNatin.Web.Features.Shared;

// Postgres can't store the character \0. No keyboard types it, so it only comes from tampering.
// Built on RegularExpression because ASP.NET only translates messages of attributes it knows.
public class NoNullCharacterAttribute() : RegularExpressionAttribute(@"[^\0]*");
