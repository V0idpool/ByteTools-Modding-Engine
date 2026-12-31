#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Serialization;

namespace ByteTools_Modding_Engine.Models
{
    public enum UnrealPropertyKind
    {
        Unknown,
        Bool,
        Byte,
        Int8,
        Int16,
        UInt16,
        Int32,
        UInt32,
        Int64,
        UInt64,
        Float,
        Double,
        Object,
        WeakObject,
        SoftObject,
        Class,
        Struct,
        Array,
        Map,
        Name,
        String,
        Enum
    }

    public sealed class UnrealLayoutOffsets
    {
        public bool IsReady { get; set; }
        public string StatusMessage { get; set; } = "Not initialized";
        public bool IsUE5 { get; set; }
        public bool UsesFNamePool { get; set; } = true;
        public bool UsesFProperty { get; set; } = true;
        public ulong GNamesAddress { get; set; }
        public ulong GObjectsAddress { get; set; }
        public ulong GWorldAddress { get; set; }
        public ulong GEngineAddress { get; set; }
        public int FNamePoolBlocksOffset { get; set; } = 0x10;
        public int FNameEntryStride { get; set; } = 2;
        public int FNameEntryHeaderSize { get; set; } = 2;
        public int FNameEntryLenShift { get; set; } = 6;
        public ulong FUObjectObjectsPtr { get; set; }
        public int FUObjectNumElements { get; set; }
        public int FUObjectItemSize { get; set; } = 24;
        public int FUObjectChunkSize { get; set; } = 65536;
        public int UObjectFlagsOffset { get; set; } = 0x08;
        public int UObjectIndexOffset { get; set; } = 0x0C;
        public int UObjectClassOffset { get; set; } = 0x10;
        public int UObjectNameOffset { get; set; } = 0x18;
        public int UObjectOuterOffset { get; set; } = 0x20;
        public int UStructSuperStructOffset { get; set; } = 0x40;
        public int UStructChildrenOffset { get; set; } = 0x48;
        public int UStructChildPropertiesOffset { get; set; } = 0x50;
        public int UStructPropertiesSizeOffset { get; set; } = 0x58;
        public int FFieldClassOffset { get; set; } = 0x08;
        public int FFieldNextOffset { get; set; } = 0x20;
        public int FFieldNameOffset { get; set; } = 0x28;
        public int FFieldClassNameOffset { get; set; } = 0x00;

        public int FPropertyArrayDimOffset { get; set; } = 0x38;
        public int FPropertyElementSizeOffset { get; set; } = 0x3C;
        public int FPropertyOffsetInternalOffset { get; set; } = 0x4C;
        public int FBoolPropertyFieldSizeOffset { get; set; } = 0x78;
        public int FBoolPropertyByteOffsetOffset { get; set; } = 0x79;
        public int FBoolPropertyByteMaskOffset { get; set; } = 0x7A;
        public int FBoolPropertyFieldMaskOffset { get; set; } = 0x7B;
        public int FObjectPropertyClassOffset { get; set; } = 0x78;
        public int FStructPropertyStructOffset { get; set; } = 0x78;
        public int FArrayPropertyInnerOffset { get; set; } = 0x78;
        public int FMapPropertyKeyPropOffset { get; set; } = 0x78;
        public int FMapPropertyValuePropOffset { get; set; } = 0x80;
        public int FMapPropertyMapLayoutOffset { get; set; } = 0x88;
        public int FEnumPropertyUnderlyingOffset { get; set; } = 0x78;
        public int FEnumPropertyEnumOffset { get; set; } = 0x80;
    }

    public sealed class UnrealPropertyMeta
    {
        public ulong PropertyAddress { get; set; }
        public string Name { get; set; } = string.Empty;
        public string TypeName { get; set; } = string.Empty;
        public string OwnerClassName { get; set; } = string.Empty;
        public UnrealPropertyKind Kind { get; set; } = UnrealPropertyKind.Unknown;
        public int Offset { get; set; }
        public int ElementSize { get; set; }
        public int ArrayDim { get; set; } = 1;
        public byte BoolByteOffset { get; set; }
        public byte BoolByteMask { get; set; }
        public byte BoolFieldMask { get; set; }
        public ulong TargetClassAddress { get; set; }
        public ulong TargetStructAddress { get; set; }
        public string TargetTypeName { get; set; } = string.Empty;
        public UnrealPropertyMeta? InnerProperty { get; set; }
        public UnrealPropertyMeta? KeyProperty { get; set; }
        public UnrealPropertyMeta? ValueProperty { get; set; }
        public int MapValueOffset { get; set; }
        public int MapSetElementSize { get; set; }

        [JsonIgnore]
        public int EffectiveByteOffset => Offset + BoolByteOffset;

        [JsonIgnore]
        public bool IsPackedBit => Kind == UnrealPropertyKind.Bool && BoolByteMask != 0 && BoolByteMask != 0xFF;

        [JsonIgnore]
        public int BitIndex => IsPackedBit ? BitOperations.TrailingZeroCount(BoolByteMask) : 0;

        [JsonIgnore]
        public bool IsExpandable => Kind is UnrealPropertyKind.Object or UnrealPropertyKind.WeakObject
            or UnrealPropertyKind.Struct or UnrealPropertyKind.Array or UnrealPropertyKind.Map;

        [JsonIgnore]
        public string DisplayType
        {
            get
            {
                if (IsPackedBit) return $"bool (bit {BitIndex}, 0x{BoolByteMask:X2})";
                if (Kind == UnrealPropertyKind.Array && InnerProperty is not null)
                    return $"TArray<{InnerProperty.DisplayType}>";
                if (Kind == UnrealPropertyKind.Map && KeyProperty is not null && ValueProperty is not null)
                    return $"TMap<{KeyProperty.DisplayType}, {ValueProperty.DisplayType}>";
                if (!string.IsNullOrWhiteSpace(TargetTypeName))
                    return Kind == UnrealPropertyKind.Struct ? TargetTypeName : $"{TargetTypeName}*";
                return !string.IsNullOrWhiteSpace(TypeName) ? TypeName : Kind.ToString();
            }
        }

        public ScanValueType ToScanValueType() => Kind switch
        {
            UnrealPropertyKind.Bool => ScanValueType.Byte,
            UnrealPropertyKind.Byte or UnrealPropertyKind.Int8 => ScanValueType.Byte,
            UnrealPropertyKind.Int16 or UnrealPropertyKind.UInt16 => ScanValueType.Int16,
            UnrealPropertyKind.Int32 or UnrealPropertyKind.UInt32 or UnrealPropertyKind.Enum => ScanValueType.Int32,
            UnrealPropertyKind.Int64 or UnrealPropertyKind.UInt64 => ScanValueType.Int64,
            UnrealPropertyKind.Float => ScanValueType.Float,
            UnrealPropertyKind.Double => ScanValueType.Double,
            _ => ScanValueType.Int32
        };
    }

    public sealed class UnrealStructInfo
    {
        public ulong StructAddress { get; set; }
        public string Name { get; set; } = string.Empty;
        public ulong SuperAddress { get; set; }
        public string SuperName { get; set; } = string.Empty;
        public int PropertiesSize { get; set; }
        public List<string> InheritanceChain { get; set; } = new();
        public List<UnrealPropertyMeta> Properties { get; set; } = new();
    }

    public sealed class UnrealObjectHit
    {
        public ulong Address { get; set; }
        public string Name { get; set; } = string.Empty;
        public string ClassName { get; set; } = string.Empty;
        public ulong ClassAddress { get; set; }
        public string OuterName { get; set; } = string.Empty;

        [JsonIgnore]
        public string DisplayText => $"0x{Address:X}  |  {ClassName}  |  {Name}";
    }

    public sealed class UnrealOwnerHit
    {
        public ulong ObjectAddress { get; set; }
        public ulong ClassAddress { get; set; }
        public string ObjectName { get; set; } = string.Empty;
        public string ClassName { get; set; } = string.Empty;
        public int OffsetInObject { get; set; }
        public string PropertyName { get; set; } = string.Empty;
        public string PropertyPath { get; set; } = string.Empty;
        public UnrealPropertyMeta? PropertyMeta { get; set; }
        public string AnchorKey { get; set; } = string.Empty;
        public bool MatchedViaContainer { get; set; }

        [JsonIgnore]
        public string Summary
        {
            get
            {
                string propPart = !string.IsNullOrWhiteSpace(PropertyPath)
                    ? $".{PropertyPath}"
                    : $" +0x{OffsetInObject:X}";
                return $"{ClassName} ({ObjectName}){propPart} @ 0x{ObjectAddress:X}";
            }
        }
    }

    public readonly struct UnrealChainHop
    {
        public readonly long Offset;
        public readonly bool Dereference;

        public UnrealChainHop(long offset, bool dereference)
        {
            Offset = offset;
            Dereference = dereference;
        }
    }

    public sealed class UnrealTreeNode
    {
        public string Label { get; set; } = string.Empty;
        public string TypeLabel { get; set; } = string.Empty;
        public string OwnerClassName { get; set; } = string.Empty;
        public ulong Address { get; set; }
        public ulong DerefObjectAddress { get; set; }
        public ulong StructMetaAddress { get; set; }
        public int OffsetFromParent { get; set; }
        public UnrealPropertyKind Kind { get; set; } = UnrealPropertyKind.Unknown;
        public UnrealPropertyMeta? PropertyMeta { get; set; }
        public bool IsArrayElement { get; set; }
        public int ArrayCount { get; set; }
        public bool CanExpand { get; set; }
        public bool ChildrenLoaded { get; set; }
        public bool IsEditable { get; set; }
        public string ValueText { get; set; } = string.Empty;
        public string RootAnchorKey { get; set; } = string.Empty;
        public string RootModuleName { get; set; } = string.Empty;
        public ulong RootModuleOffset { get; set; }
        public List<UnrealChainHop> PathHops { get; set; } = new();

        public bool IsPackedBit => PropertyMeta is not null && PropertyMeta.IsPackedBit;
        public byte BitMask => PropertyMeta is not null && PropertyMeta.IsPackedBit ? PropertyMeta.BoolByteMask : (byte)0;
        public int BitIndex => PropertyMeta is not null && PropertyMeta.IsPackedBit ? PropertyMeta.BitIndex : 0;

        public PointerChain? BuildPointerChain()
        {
            if (string.IsNullOrWhiteSpace(RootAnchorKey) && string.IsNullOrWhiteSpace(RootModuleName))
                return null;

            long pendingOffset = (long)RootModuleOffset;
            ulong baseOffset = 0;
            bool baseSet = false;
            var offsets = new List<long>();

            for (int i = 0; i < PathHops.Count; i++)
            {
                UnrealChainHop hop = PathHops[i];
                pendingOffset += hop.Offset;

                if (hop.Dereference)
                {
                    if (!baseSet)
                    {
                        baseOffset = unchecked((ulong)Math.Max(0L, pendingOffset));
                        baseSet = true;
                    }
                    else
                    {
                        offsets.Add(pendingOffset);
                    }
                    pendingOffset = 0;
                }
            }

            if (!baseSet)
            {
                baseOffset = unchecked((ulong)Math.Max(0L, pendingOffset));
            }
            else
            {
                offsets.Add(pendingOffset);
            }

            return new PointerChain
            {
                AnchorKey = RootAnchorKey,
                ModuleName = string.IsNullOrWhiteSpace(RootAnchorKey) ? RootModuleName : string.Empty,
                BaseOffset = baseOffset,
                Offsets = offsets.ToArray(),
                Confidence = !string.IsNullOrWhiteSpace(RootAnchorKey) ? 95 : 85,
                ResolvedAddress = Address
            };
        }

        public string FormatTreeText()
        {
            string offStr = IsArrayElement ? Label : $"+0x{OffsetFromParent:X3}  {Label}";
            string valStr = string.IsNullOrWhiteSpace(ValueText) ? string.Empty : $"  =  {ValueText}";
            return $"{offStr}   [{TypeLabel}]{valStr}";
        }
    }
}