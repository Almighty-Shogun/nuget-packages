# Format Rules

Format rules validate common string formats such as email addresses, URLs, identifiers, JSON, IP addresses, and MAC addresses. `null` and empty values pass and a value that is not a string fails, so add a presence rule when the field is mandatory.

## Email

Requires the value to be an email address accepted by `System.ComponentModel.DataAnnotations.EmailAddressAttribute`.

::: code-group

```csharp [Attribute.cs]
[Email]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Email)
    .Email();
```

:::

## HexColor

Requires the value to be a hexadecimal color value in three-, four-, six-, or eight-digit form. The leading `#` is required.

::: code-group

```csharp [Attribute.cs]
[HexColor]
```

```csharp [FluentRule.cs]
RuleFor(x => x.BrandColor)
    .HexColor();
```

:::

## Uuid

Requires the value to be text that `Guid.TryParse` accepts, without leading or trailing whitespace.

::: code-group

```csharp [Attribute.cs]
[Uuid]
```

```csharp [FluentRule.cs]
RuleFor(x => x.ExternalId)
    .Uuid();
```

:::

## Ulid

Requires the value to be 26 Crockford Base32 characters in any case, starting with a digit from `0` to `7`.

::: code-group

```csharp [Attribute.cs]
[Ulid]
```

```csharp [FluentRule.cs]
RuleFor(x => x.PublicId)
    .Ulid();
```

:::

## Ip

Requires the value to be an IPv4 address of four dot-separated decimal parts, each of one to three digits without a leading zero, or an IPv6 address that `IPAddress.TryParse` accepts, scope IDs such as `fe80::1%3` included.

::: code-group

```csharp [Attribute.cs]
[Ip]
```

```csharp [FluentRule.cs]
RuleFor(x => x.ClientIp)
    .Ip();
```

:::

## Ipv4

Requires the value to be an IPv4 address of four dot-separated decimal parts, each of one to three digits without a leading zero, so short forms such as `127.1` fail.

::: code-group

```csharp [Attribute.cs]
[Ipv4]
```

```csharp [FluentRule.cs]
RuleFor(x => x.ClientIp)
    .Ipv4();
```

:::

## Ipv6

Requires the value to be an IPv6 address that `IPAddress.TryParse` accepts, scope IDs such as `fe80::1%3` included.

::: code-group

```csharp [Attribute.cs]
[Ipv6]
```

```csharp [FluentRule.cs]
RuleFor(x => x.ClientIp)
    .Ipv6();
```

:::

## MacAddress

Requires the value to be six two-digit hexadecimal groups separated by one separator used throughout, either colons or dashes, or 12 hexadecimal digits with no separator.

::: code-group

```csharp [Attribute.cs]
[MacAddress]
```

```csharp [FluentRule.cs]
RuleFor(x => x.DeviceAddress)
    .MacAddress();
```

:::

## Json

Requires the value to be text that parses as JSON.

::: code-group

```csharp [Attribute.cs]
[Json]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Metadata)
    .Json();
```

:::

## Url

Requires the value to be an absolute HTTP or HTTPS URL, without leading or trailing whitespace.

::: code-group

```csharp [Attribute.cs]
[Url]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Website)
    .Url();
```

:::

## Timezone

Requires the value to be a time zone identifier the host system recognizes.

::: code-group

```csharp [Attribute.cs]
[Timezone]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Timezone)
    .Timezone();
```

:::
