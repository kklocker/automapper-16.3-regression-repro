namespace AmRepro;

public enum Color
{
    Red,
    Green,
    Blue,
}

public enum ColorDto
{
    Red,
    Green,
    Blue,
}

public class Address
{
    public string A1 { get; set; }
    public string A2 { get; set; }
    public string A3 { get; set; }
    public string A4 { get; set; }
    public string A5 { get; set; }
    public int N1 { get; set; }
    public int N2 { get; set; }
    public int? N3 { get; set; }
    public DateTime D1 { get; set; }
    public Color C1 { get; set; }
}

public class AddressDto
{
    public string A1 { get; set; }
    public string A2 { get; set; }
    public string A3 { get; set; }
    public string A4 { get; set; }
    public string A5 { get; set; }
    public int N1 { get; set; }
    public int N2 { get; set; }
    public int N3 { get; set; }
    public DateTime D1 { get; set; }
    public ColorDto C1 { get; set; }
}

public class Child
{
    public int I1 { get; set; }
    public int I2 { get; set; }
    public int I3 { get; set; }
    public int I4 { get; set; }
    public string S1 { get; set; }
    public string S2 { get; set; }
    public string S3 { get; set; }
    public string S4 { get; set; }
    public decimal M1 { get; set; }
    public decimal M2 { get; set; }
    public DateTime D1 { get; set; }
    public Color C1 { get; set; }
    public int? N1 { get; set; }
    public bool B1 { get; set; }
    public Guid G1 { get; set; }
}

public class ChildDto
{
    public int I1 { get; set; }
    public int I2 { get; set; }
    public int I3 { get; set; }
    public int I4 { get; set; }
    public string S1 { get; set; }
    public string S2 { get; set; }
    public string S3 { get; set; }
    public string S4 { get; set; }
    public decimal M1 { get; set; }
    public decimal M2 { get; set; }
    public DateTime D1 { get; set; }
    public ColorDto C1 { get; set; }
    public int N1 { get; set; }
    public bool B1 { get; set; }
    public Guid G1 { get; set; }
}

public class Order
{
    public int I1 { get; set; }
    public int I2 { get; set; }
    public int I3 { get; set; }
    public int I4 { get; set; }
    public int I5 { get; set; }
    public int I6 { get; set; }
    public string S1 { get; set; }
    public string S2 { get; set; }
    public string S3 { get; set; }
    public string S4 { get; set; }
    public string S5 { get; set; }
    public string S6 { get; set; }
    public decimal M1 { get; set; }
    public decimal M2 { get; set; }
    public decimal M3 { get; set; }
    public decimal M4 { get; set; }
    public DateTime D1 { get; set; }
    public DateTime D2 { get; set; }
    public DateTime D3 { get; set; }
    public Color C1 { get; set; }
    public Color C2 { get; set; }
    public Color C3 { get; set; }
    public int? N1 { get; set; }
    public int? N2 { get; set; }
    public int? N3 { get; set; }
    public Guid G1 { get; set; }
    public Guid G2 { get; set; }
    public bool B1 { get; set; }
    public bool B2 { get; set; }
    public bool B3 { get; set; }
    public Address Address { get; set; }
    public List<Child> Children { get; set; }
}

public class OrderDto
{
    public int I1 { get; set; }
    public int I2 { get; set; }
    public int I3 { get; set; }
    public int I4 { get; set; }
    public int I5 { get; set; }
    public int I6 { get; set; }
    public string S1 { get; set; }
    public string S2 { get; set; }
    public string S3 { get; set; }
    public string S4 { get; set; }
    public string S5 { get; set; }
    public string S6 { get; set; }
    public decimal M1 { get; set; }
    public decimal M2 { get; set; }
    public decimal M3 { get; set; }
    public decimal M4 { get; set; }
    public DateTime D1 { get; set; }
    public DateTime D2 { get; set; }
    public DateTime D3 { get; set; }
    public ColorDto C1 { get; set; }
    public ColorDto C2 { get; set; }
    public ColorDto C3 { get; set; }
    public int N1 { get; set; }
    public int N2 { get; set; }
    public int N3 { get; set; }
    public Guid G1 { get; set; }
    public Guid G2 { get; set; }
    public bool B1 { get; set; }
    public bool B2 { get; set; }
    public bool B3 { get; set; }
    public AddressDto Address { get; set; }
    public List<ChildDto> Children { get; set; }
}

public class BaseEntity
{
    public int Id { get; set; }
    public string Name { get; set; }
    public decimal Amount { get; set; }
    public DateTime Created { get; set; }
    public Color Color { get; set; }
    public int? Parent { get; set; }
    public bool Active { get; set; }
    public string Code { get; set; }
    public Address Address { get; set; }
}

public class BaseDto
{
    public int Id { get; set; }
    public string Name { get; set; }
    public decimal Amount { get; set; }
    public DateTime Created { get; set; }
    public ColorDto Color { get; set; }
    public int Parent { get; set; }
    public bool Active { get; set; }
    public string Code { get; set; }
    public AddressDto Address { get; set; }
}

public class DerivedEntity : BaseEntity
{
    public int X1 { get; set; }
    public int X2 { get; set; }
    public string X3 { get; set; }
    public string X4 { get; set; }
    public decimal X5 { get; set; }
    public DateTime X6 { get; set; }
    public Color X7 { get; set; }
    public int? X8 { get; set; }
    public Guid X9 { get; set; }
    public List<Child> Kids { get; set; }
}

public class DerivedDto : BaseDto
{
    public int X1 { get; set; }
    public int X2 { get; set; }
    public string X3 { get; set; }
    public string X4 { get; set; }
    public decimal X5 { get; set; }
    public DateTime X6 { get; set; }
    public ColorDto X7 { get; set; }
    public int X8 { get; set; }
    public Guid X9 { get; set; }
    public List<ChildDto> Kids { get; set; }
}

// second derived pair that uses IncludeBase
public class Derived2Entity : BaseEntity
{
    public int Y1 { get; set; }
    public string Y2 { get; set; }
    public decimal Y3 { get; set; }
    public Child Kid { get; set; }
}

public class Derived2Dto : BaseDto
{
    public int Y1 { get; set; }
    public string Y2 { get; set; }
    public decimal Y3 { get; set; }
    public ChildDto Kid { get; set; }
}

public static class Data
{
    public static Order MakeOrder() => new()
    {
        I1 = 1,
        S1 = "a",
        M1 = 1.5m,
        D1 = DateTime.UtcNow,
        C1 = Color.Green,
        N1 = 3,
        G1 = Guid.NewGuid(),
        B1 = true,
        Address = new Address { A1 = "x", N3 = 4, D1 = DateTime.UtcNow, C1 = Color.Blue },
        Children = [.. Enumerable.Range(0, 5).Select(i => new Child { I1 = i, S1 = "c" + i, N1 = i, C1 = Color.Red })],
    };

    public static DerivedEntity MakeDerived() => new()
    {
        Id = 1,
        Name = "n",
        Amount = 2m,
        Created = DateTime.UtcNow,
        Parent = 5,
        X1 = 2,
        X3 = "z",
        X7 = Color.Blue,
        Address = new Address { A1 = "x", N3 = 4 },
        Kids = [new Child { I1 = 1 }, new Child { I1 = 2 }],
    };

    public static Derived2Entity MakeDerived2() => new()
    {
        Id = 1,
        Name = "n",
        Y1 = 2,
        Kid = new Child { I1 = 1 },
        Address = new Address { A1 = "x" },
    };
}
