namespace AppointmentsApi.Models;

// Important !

// Aggregate pattern
// The aggregate pattern is a specific software design pattern within DDD. It promotes the collection
// of related entities and aggregates them into a unit. Aggregates make it easier to define ownership
// of elements in large systems. They define consistency boundaries within which all changes must
// be made through a single, controlled entry point, the aggregate root. This design organizes the
// model and serves as a guardrail to prevent accidental data corruption and business rule violations.

// By requiring that all state changes pass through the aggregate, developers are discouraged (and
// often technically prevented) from directly manipulating the internal state of nested entities or
// related data. This isolation ensures that internal invariants are not violated due to partial updates
// or inconsistent interactions across modules or services. After identifying the different contexts
// in the domain, we can extract the data we need from potentially multiple contexts and sources
// and model them.

// ----------------------------------------------------------------

// Important !

// Aggregates and aggregate roots
// An aggregate comprises one or more entities and value objects that interact in one way or another.
// This interaction then encourages us to treat them as a unit for data changes. We also want to
// ensure consistency in the aggregate before making changes. 

// Consider a Patient aggregate in a healthcare management system. We can identify the different
// components, such as the following:
// Aggregate root: Patient entity identified by a unique patient ID
// Entities: Medical Record, Appointment, and Prescription entities associated with the patient
// Value objects: Address, contact information, and insurance details value objects

// All interactions with the patient’s data, such as updating contact information or adding a new
// medical record, are performed through the Patient aggregate root. This approach ensures that
// all business rules related to the patient are enforced consistently. 

// Aggregates make enforcing specific rules for data and validation across multiple objects easier.
// For example, a patient can have multiple addresses but needs to have at least one to be in a
// valid state. These constraints are more easily applied from a higher root level. It is also easier to
// ensure that data changes according to the ACID principles. Treating each aggregate as a selfcontained consistency boundary and ensuring that all changes to an aggregate are made through
// the aggregate root make it easier to ensure that changes are treated as a single unit of work. This
// ensures transactional guarantees, even if eventual consistency is used between aggregates or
// services.

// The aggregate roots also help us maintain invariants, which are non-negotiable conditions that
// ensure the system is consistent. An invariant is a rule that defines valid states for a domain model
// and must be consistently enforced to maintain business correctness. 

// ----------------------------------------------------------------

// In applications not built using the DDD approach, we tend to have simple classes that model an
// entity’s data attributes. At this point, most of the entity’s logic and behavior are implemented at
// the business logic layer, not in the model itself. We call these anemic models. In DDD, we begin
// to implement implicit behaviors in the form of methods, turning the model into a rich model. 

// It is good to appreciate the difference between an anemic model and a rich model. A rich model
// is more behavioral and fits what we have described, that is, a model that implements methods
// for tasks relative to the model within the domain. An anemic model is more data-centric and
// tends only to implement properties. Anemic models are usually implemented as child entities,
// where there is no special logic. The logic is implemented in the aggregate root or the business
// logic layers. Anemic domain models are implemented using procedural style programming. This
// means the model has no behaviors and only exposes properties for the data points it will store.
// We then tend to put all our behavior in service objects in the business layer and risk ending up
// with spaghetti code, thus losing the advantages a domain model provides

// Still anemic entity model
public class Patient : BaseEntity<int>
{
    public Patient(string name, string sex, int? primaryDoctorId = null)
    {
        Name = name;
        Sex = sex;
        PrimaryDoctorId = primaryDoctorId;
    }

    public Patient(int id)
    {
        Id = id;
    }

    private Patient()
    {
    }

    public string Name { get; private set; }
    public string Sex { get; private set; }
    public int? PrimaryDoctorId { get; private set; }

    public void UpdateName(string name)
    {
        Name = name;
    }

    public override string ToString()
    {
        return Name;
    }
}

// Enforcing encapsulation in your class is a good idea by requiring values to be set upon the instantiation
// of the object. Your decision on how rich or anemic your model is depends on the use or general
// operations of the microservice. Anemic models might be perfect for simpler CRUDservices, where
// DDD might be a stretch for what you need to design the system. It is more simply used to model our
// persistence models since we only use the model for data storage and CRUD purposes. 

// public class Patient : BaseEntity<Guid>
// {
//     public string Name { get; private set; }
//     public string Sex { get; private set; }
//     public Guid? PrimaryDoctorId { get; private set; }
// }

// Consider designing our data objects for an ORM tool, where we must consider the implications of
// all Create, Read, Update, and Delete (CRUD) operations against our data. Based on the general
// design pattern of our entity classes, we would place navigation objects inside both entities in
// the relationship, but this could lead to cascading issues if not appropriately managed. This is
// a crucial design decision, as it is sometimes better to remove the navigation object, sacrificing
// some of the magic of Entity Framework, and retain greater control and predictability of how our
// models will interact. By keeping only the foreign key reference, we can better enforce one-way
// aggregate relationships with non-root entities. 

// This is why we might only reference PrimaryDoctorId and not include the PrimaryDoctor
// navigation property. In the case of microservices, PrimaryDoctor might be an entity in a separate
// service and doesn’t need a physical presence in the current patient management service. 

// Domain entities, at their most basic, represent the data attributes of a scoped entity but can have
// methods that implement behaviors and logic that are only beneficial for the specific domain or
// entity