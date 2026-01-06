namespace Basanos.Runtime.Planet {
    /// <summary>
    /// A scientific source reference with ID, title, and URL.
    /// </summary>
    public readonly struct Reference {
        public readonly string ID;
        public readonly string Title;
        public readonly string URL;
        
        public Reference(string id, string title, string url) {
            ID = id;
            Title = title;
            URL = url;
        }
        
        public override string ToString() => $"[{ID}] {Title}";
    }
    
    /// <summary>
    /// A single value linked to its scientific source references.
    /// Supports implicit conversion to the underlying type for seamless usage.
    /// </summary>
    /// <typeparam name="T">The value type (float, int, etc.)</typeparam>
    public readonly struct ReferencedValue<T> where T : struct {
        public readonly T Value;
        public readonly string Quote;
        public readonly string[] ReferenceIDs;
        
        public ReferencedValue(T value, string quote, params string[] referenceIDs) {
            Value = value;
            Quote = quote;
            ReferenceIDs = referenceIDs;
        }
        
        /// <summary>Implicit conversion to T for direct value access.</summary>
        public static implicit operator T(ReferencedValue<T> rv) => rv.Value;
        
        public override string ToString() => $"{Value} (Refs: {string.Join(", ", ReferenceIDs)})";
    }
    
    /// <summary>
    /// A min/max range linked to its scientific source references.
    /// Commonly used for geological values that span a range.
    /// </summary>
    public readonly struct ReferencedRange {
        public readonly float Min;
        public readonly float Max;
        public readonly string Quote;
        public readonly string[] ReferenceIDs;
        
        public ReferencedRange(float min, float max, string quote, params string[] referenceIDs) {
            Min = min;
            Max = max;
            Quote = quote;
            ReferenceIDs = referenceIDs;
        }
        
        /// <summary>Returns the midpoint of the range.</summary>
        public float Mid => (Min + Max) * 0.5f;
        
        /// <summary>Returns the span of the range (Max - Min).</summary>
        public float Span => Max - Min;
        
        /// <summary>Linearly interpolates between Min and Max.</summary>
        public float Lerp(float t) => Min + (Max - Min) * t;
        
        public override string ToString() => $"{Min}–{Max} (Refs: {string.Join(", ", ReferenceIDs)})";
    }
    
    /// <summary>
    /// An integer min/max range linked to its scientific source references.
    /// </summary>
    public readonly struct ReferencedRangeInt {
        public readonly int Min;
        public readonly int Max;
        public readonly string Quote;
        public readonly string[] ReferenceIDs;
        
        public ReferencedRangeInt(int min, int max, string quote, params string[] referenceIDs) {
            Min = min;
            Max = max;
            Quote = quote;
            ReferenceIDs = referenceIDs;
        }
        
        /// <summary>Returns the midpoint of the range.</summary>
        public float Mid => (Min + Max) * 0.5f;
        
        /// <summary>Returns the span of the range (Max - Min).</summary>
        public int Span => Max - Min;
        
        /// <summary>Linearly interpolates between Min and Max.</summary>
        public float Lerp(float t) => Min + (Max - Min) * t;
        
        public override string ToString() => $"{Min}–{Max} (Refs: {string.Join(", ", ReferenceIDs)})";
    }
}

