using Newtonsoft.Json;

namespace CodeDesignPlus.Net.Microservice.Users.Domain.ValueObjects;

/// <summary>
/// Where the user can be reached: postal address, phone and email addresses.
/// </summary>
public sealed partial class ContactInfo
{
    /// <summary>
    /// The street address.
    /// </summary>
    /// <example>Calle 10 # 43A-30, Torre 2, Apto 804</example>
    public string? Address { get; private set; }

    /// <summary>
    /// The city.
    /// </summary>
    /// <example>Medellín</example>
    public string? City { get; private set; }

    /// <summary>
    /// The department or state.
    /// </summary>
    /// <example>Antioquia</example>
    public string? State { get; private set; }

    /// <summary>
    /// The country.
    /// </summary>
    /// <example>Colombia</example>
    public string? Country { get; private set; }

    /// <summary>
    /// The postal code.
    /// </summary>
    /// <example>050021</example>
    public string? PostalCode { get; private set; }

    /// <summary>
    /// The contact phone number, with the country code.
    /// </summary>
    /// <example>+573001234567</example>
    public string? Phone { get; private set; }

    /// <summary>
    /// The contact email addresses.
    /// </summary>
    /// <example>["maria.gomez@gmail.com"]</example>
    public string[] Email { get; private set; } = [];

    public ContactInfo()
    {
    }

    [JsonConstructor]
    public ContactInfo(string address, string city, string state, string country, string postalCode, string phone, string[] email)
    {
        Address = address;
        City = city;
        State = state;
        Country = country;
        PostalCode = postalCode;
        Phone = phone;
        Email = email;
    }

    public static ContactInfo Create(string address, string city, string state, string country, string postalCode, string phone, string[] email)
    {
        return new ContactInfo(address, city, state, country, postalCode, phone, email);
    }
}
