namespace AppointmentsApi.Models;

// Decisions made in DDD are driven by behavior, but behaviors require objects. These objects are
// referred to as entities. An entity is a representation of data in your system, something that you
// need to be able to retrieve, manipulate, and store data on. Entities also typically have an identity
// key, most commonly an auto-incrementing integer or a Globally Unique Identifier (GUID) value

public abstract class BaseEntity<TId>
{
    public TId Id { get; set; }
}

// The BaseEntity class will take a generic type parameter, allowing us to set the Id type as needed.
// We also ensure that we set the class type as abstract to prevent independent instantiation of BaseEntity. 

// It is vital to establish a central entity or aggregate root for your system and then design all other
// parts around it. For instance, appointment booking is the most central operation of our system,
// so all other entities are just referenced. In another scope, patient record management is the most
// integral part, so we want to make that aspect as robust as possible. 