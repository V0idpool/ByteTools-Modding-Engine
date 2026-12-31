#nullable enable

using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace ByteTools_Modding_Engine.Models
{
    public enum UnityBackendKind
    {
        Unknown,
        Mono,
        Il2Cpp
    }

    public enum UnityFieldKind
    {
        Unknown,
        Bool,
        Char,
        Int8,
        Byte,
        Int16,
        UInt16,
        Int32,
        UInt32,
        Int64,
        UInt64,
        Float,
        Double,
        String,
        Enum,
        Struct,
        Class,
        Array,
        List,
        Dictionary,
        IntPtr
    }

    public enum UnityVirtualNodeKind
    {
        None,
        StaticFields,
        GameObjectComponents
    }

    public sealed class UnityLayoutInfo
    {
        public bool IsReady { get; set; }
        public UnityBackendKind Backend { get; set; } = UnityBackendKind.Unknown;
        public string StatusMessage { get; set; } = "Not initialized";
        public string RuntimeModuleName { get; set; } = string.Empty;
        public ulong RuntimeModuleBase { get; set; }
        public ulong RootDomainAddress { get; set; }
        public ulong MetadataHeaderAddress { get; set; }
        public ulong TypeInfoTableAddress { get; set; }
        public int MetadataVersion { get; set; }
        public int AssemblyCount { get; set; }
        public int ClassCount { get; set; }
        public int LiveClassCount { get; set; }
        public int LiveInstanceCount { get; set; }
        public string MetadataSource { get; set; } = string.Empty;
        public int MonoDomainAssembliesOffset { get; set; } = -1;
        public int MonoAssemblyImageOffset { get; set; } = -1;
        public int MonoImageClassCacheOffset { get; set; } = -1;
        public int MonoClassParentOffset { get; set; } = 0x30;
        public int MonoClassNameOffset { get; set; } = 0x48;
        public int MonoClassNamespaceOffset { get; set; } = 0x50;
        public int MonoClassInstanceSizeOffset { get; set; } = 0x20;
        public int MonoClassFieldsOffset { get; set; } = 0x98;
        public int MonoClassFieldCountOffset { get; set; } = 0x100;
        public int MonoClassRuntimeInfoOffset { get; set; } = 0xD0;
        public int MonoClassNextCacheOffset { get; set; } = 0x108;
        public int MonoVTableDataOffset { get; set; } = 0x40;
        public int Il2CppClassParentOffset { get; set; } = 0x58;
        public int Il2CppClassFieldsOffset { get; set; } = 0x80;
        public int Il2CppClassStaticFieldsOffset { get; set; } = -1;
        public bool Il2CppStaticFieldsVerified { get; set; }
        public int Il2CppClassInstanceSizeOffset { get; set; } = 0xF8;
        public int Il2CppClassFieldCountOffset { get; set; } = 0x120;
        public int NativeComponentGameObjectOffset { get; set; } = -1;
        public int NativeGameObjectComponentsOffset { get; set; } = -1;
        public int NativeObjectNameOffset { get; set; } = -1;
        public ulong GameObjectManagerSlot { get; set; }
        public ulong GameObjectManagerAddress { get; set; }
    }

    public sealed class UnityFieldMeta
    {
        public string Name { get; set; } = string.Empty;
        public string TypeName { get; set; } = string.Empty;
        public string OwnerClassName { get; set; } = string.Empty;
        public UnityFieldKind Kind { get; set; } = UnityFieldKind.Unknown;
        public int Offset { get; set; }
        public bool IsStatic { get; set; }
        public bool IsConst { get; set; }
        public bool IsReadOnly { get; set; }
        public bool HasFieldRva { get; set; }
        public byte RawTypeEnum { get; set; }
        public ulong TargetClassAddress { get; set; }
        public int TargetTypeDefIndex { get; set; } = -1;
        public UnityFieldKind EnumUnderlyingKind { get; set; } = UnityFieldKind.Int32;
        public int EnumByteSize { get; set; } = 4;
        public UnityFieldKind ElementKind { get; set; } = UnityFieldKind.Unknown;
        public string ElementTypeName { get; set; } = string.Empty;
        public ulong ElementClassAddress { get; set; }
        public int ElementTypeDefIndex { get; set; } = -1;
        public int ElementSize { get; set; }
        public UnityFieldKind KeyKind { get; set; } = UnityFieldKind.Unknown;
        public string KeyTypeName { get; set; } = string.Empty;
        public ulong KeyClassAddress { get; set; }
        public int KeySize { get; set; }

        [JsonIgnore]
        public string DisplayName => FormatBackingFieldName(Name);

        [JsonIgnore]
        public bool IsExpandable => Kind is UnityFieldKind.Class or UnityFieldKind.Struct
            or UnityFieldKind.Array or UnityFieldKind.List or UnityFieldKind.Dictionary;

        [JsonIgnore]
        public string DisplayType
        {
            get
            {
                if (Kind == UnityFieldKind.Array && !string.IsNullOrWhiteSpace(ElementTypeName))
                    return $"{ElementTypeName}[]";
                if (Kind == UnityFieldKind.List && !string.IsNullOrWhiteSpace(ElementTypeName))
                    return $"List<{ElementTypeName}>";
                if (Kind == UnityFieldKind.Dictionary && !string.IsNullOrWhiteSpace(KeyTypeName) && !string.IsNullOrWhiteSpace(ElementTypeName))
                    return $"Dictionary<{KeyTypeName}, {ElementTypeName}>";
                if (!string.IsNullOrWhiteSpace(TypeName)) return TypeName;
                return Kind switch
                {
                    UnityFieldKind.Bool => "bool",
                    UnityFieldKind.Char => "char",
                    UnityFieldKind.Int8 => "sbyte",
                    UnityFieldKind.Byte => "byte",
                    UnityFieldKind.Int16 => "short",
                    UnityFieldKind.UInt16 => "ushort",
                    UnityFieldKind.Int32 => "int",
                    UnityFieldKind.UInt32 => "uint",
                    UnityFieldKind.Int64 => "long",
                    UnityFieldKind.UInt64 => "ulong",
                    UnityFieldKind.Float => "float",
                    UnityFieldKind.Double => "double",
                    UnityFieldKind.String => "string",
                    UnityFieldKind.IntPtr => "IntPtr",
                    _ => Kind.ToString()
                };
            }
        }

        public ScanValueType ToScanValueType()
        {
            if (Kind == UnityFieldKind.Enum)
            {
                return EnumByteSize switch
                {
                    1 => ScanValueType.Byte,
                    2 => ScanValueType.Int16,
                    8 => ScanValueType.Int64,
                    _ => ScanValueType.Int32
                };
            }

            return Kind switch
            {
                UnityFieldKind.Bool or UnityFieldKind.Byte or UnityFieldKind.Int8 => ScanValueType.Byte,
                UnityFieldKind.Int16 or UnityFieldKind.UInt16 or UnityFieldKind.Char => ScanValueType.Int16,
                UnityFieldKind.Int32 or UnityFieldKind.UInt32 => ScanValueType.Int32,
                UnityFieldKind.Int64 or UnityFieldKind.UInt64 or UnityFieldKind.IntPtr => ScanValueType.Int64,
                UnityFieldKind.Float => ScanValueType.Float,
                UnityFieldKind.Double => ScanValueType.Double,
                _ => ScanValueType.Int32
            };
        }

        public static string FormatBackingFieldName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return string.Empty;
            if (rawName.StartsWith('<') && rawName.EndsWith(">k__BackingField", StringComparison.Ordinal))
            {
                int end = rawName.IndexOf('>');
                if (end > 1) return $"{rawName[1..end]} [prop]";
            }
            return rawName;
        }
    }

    public sealed class UnityClassInfo
    {
        public ulong ClassAddress { get; set; }
        public ulong MonoVTableAddress { get; set; }
        public int TypeDefIndex { get; set; } = -1;
        public string AssemblyName { get; set; } = string.Empty;
        public string Namespace { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public ulong ParentAddress { get; set; }
        public int ParentTypeDefIndex { get; set; } = -1;
        public string ParentName { get; set; } = string.Empty;
        public int InstanceSize { get; set; }
        public ulong StaticFieldsAddress { get; set; }
        public bool IsValueType { get; set; }
        public bool IsEnum { get; set; }
        public UnityFieldKind EnumUnderlyingKind { get; set; } = UnityFieldKind.Unknown;
        public int EnumByteSize { get; set; } = 4;
        public bool IsUnityObject { get; set; }
        public bool IsMonoBehaviour { get; set; }
        public bool RuntimeMetaLoaded { get; set; }
        public bool FieldsLoaded { get; set; }
        public List<UnityFieldMeta> Fields { get; set; } = new();

        [JsonIgnore]
        public string FullName => string.IsNullOrWhiteSpace(Namespace) ? Name : $"{Namespace}.{Name}";

        [JsonIgnore]
        public bool IsGameScript =>
            AssemblyName.StartsWith("Assembly-CSharp", StringComparison.OrdinalIgnoreCase) ||
            (!AssemblyName.StartsWith("System", StringComparison.OrdinalIgnoreCase) &&
             !AssemblyName.StartsWith("mscorlib", StringComparison.OrdinalIgnoreCase) &&
             !AssemblyName.StartsWith("UnityEngine", StringComparison.OrdinalIgnoreCase) &&
             !AssemblyName.StartsWith("Unity.", StringComparison.OrdinalIgnoreCase) &&
             !AssemblyName.StartsWith("Mono.", StringComparison.OrdinalIgnoreCase) &&
             !AssemblyName.StartsWith("netstandard", StringComparison.OrdinalIgnoreCase));
    }

    public sealed class UnityLiveInstanceHit
    {
        public ulong InstanceAddress { get; set; }
        public ulong ClassAddress { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public string ClassFullName { get; set; } = string.Empty;
        public string AssemblyName { get; set; } = string.Empty;
        public string GameObjectName { get; set; } = string.Empty;
        public ulong NativeObjectPtr { get; set; }
        public bool IsUnityObject { get; set; }
        public string AnchorKey { get; set; } = string.Empty;
        public int Priority { get; set; }

        [JsonIgnore]
        public bool IsDestroyed => IsUnityObject && NativeObjectPtr < 0x10000UL;

        [JsonIgnore]
        public string DisplayText
        {
            get
            {
                string goTag = !string.IsNullOrWhiteSpace(GameObjectName) ? $"{GameObjectName} :: " : string.Empty;
                string stateTag = IsDestroyed ? " [DESTROYED]" : string.Empty;
                return $"0x{InstanceAddress:X}  |  {goTag}{ClassFullName}{stateTag}";
            }
        }
    }

    public sealed class UnityOwnerHit
    {
        public ulong InstanceAddress { get; set; }
        public ulong ClassAddress { get; set; }
        public string ClassFullName { get; set; } = string.Empty;
        public string GameObjectName { get; set; } = string.Empty;
        public int OffsetInInstance { get; set; }
        public string FieldName { get; set; } = string.Empty;
        public string FieldPath { get; set; } = string.Empty;
        public UnityFieldMeta? FieldMeta { get; set; }
        public string AnchorKey { get; set; } = string.Empty;
        public bool IsDestroyed { get; set; }

        [JsonIgnore]
        public string Summary
        {
            get
            {
                string goTag = !string.IsNullOrWhiteSpace(GameObjectName) ? $"{GameObjectName} -> " : string.Empty;
                string fld = !string.IsNullOrWhiteSpace(FieldPath) ? $".{FieldPath}" : $" +0x{OffsetInInstance:X}";
                return $"{goTag}{ClassFullName}{fld} @ 0x{InstanceAddress:X}";
            }
        }
    }

    public sealed class UnityLiveFieldHit
    {
        public ulong InstanceAddress { get; set; }
        public ulong ClassAddress { get; set; }
        public ulong FieldAddress { get; set; }
        public string ClassFullName { get; set; } = string.Empty;
        public string GameObjectName { get; set; } = string.Empty;
        public string FieldName { get; set; } = string.Empty;
        public string FieldDisplayName { get; set; } = string.Empty;
        public string FieldType { get; set; } = string.Empty;
        public UnityFieldKind FieldKind { get; set; } = UnityFieldKind.Unknown;
        public int FieldOffset { get; set; }
        public string ValueText { get; set; } = string.Empty;
        public string AnchorKey { get; set; } = string.Empty;
        public UnityFieldMeta? FieldMeta { get; set; }
        public int Score { get; set; }

        [JsonIgnore]
        public string DisplayText
        {
            get
            {
                string goTag = !string.IsNullOrWhiteSpace(GameObjectName) ? $"{GameObjectName} :: " : string.Empty;
                return $"{goTag}{ClassFullName}.{FieldDisplayName} [{FieldType}] = {ValueText}  (0x{FieldAddress:X})";
            }
        }
    }

    public sealed class UnitySingletonHit
    {
        public string AnchorKey { get; set; } = string.Empty;
        public string ClassFullName { get; set; } = string.Empty;
        public string FieldName { get; set; } = string.Empty;
        public ulong ClassAddress { get; set; }
        public ulong StaticSlotAddress { get; set; }
        public ulong InstanceAddress { get; set; }
        public int FieldOffset { get; set; }
        public bool IsStaticClass { get; set; }

        [JsonIgnore]
        public string DisplayText => IsStaticClass
            ? $"0x{StaticSlotAddress:X}  |  [STATIC] {ClassFullName}"
            : $"0x{InstanceAddress:X}  |  {ClassFullName}.{FieldName}";
    }

    public sealed class UnityGameObjectHit
    {
        public ulong NativeGameObjectAddress { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Tag { get; set; }
        public int Layer { get; set; }
        public List<(ulong ManagedAddress, ulong ClassAddress, string ClassName)> Components { get; set; } = new();

        [JsonIgnore]
        public string DisplayText => $"0x{NativeGameObjectAddress:X}  |  {Name} ({Components.Count} script(s))";
    }

    public readonly struct UnityChainHop
    {
        public readonly long Offset;
        public readonly bool Dereference;

        public UnityChainHop(long offset, bool dereference)
        {
            Offset = offset;
            Dereference = dereference;
        }
    }

    public sealed class UnityTreeNode
    {
        public string Label { get; set; } = string.Empty;
        public string DisplayLabel { get; set; } = string.Empty;
        public string TypeLabel { get; set; } = string.Empty;
        public string OwnerClassName { get; set; } = string.Empty;
        public ulong Address { get; set; }
        public ulong DerefObjectAddress { get; set; }
        public ulong ClassMetaAddress { get; set; }
        public int TypeDefIndex { get; set; } = -1;
        public int OffsetFromParent { get; set; }
        public UnityFieldKind Kind { get; set; } = UnityFieldKind.Unknown;
        public UnityVirtualNodeKind VirtualKind { get; set; } = UnityVirtualNodeKind.None;
        public UnityFieldMeta? FieldMeta { get; set; }
        public bool IsStaticField { get; set; }
        public bool IsArrayElement { get; set; }
        public bool IsDestroyedUnityObject { get; set; }
        public int ArrayCount { get; set; }
        public bool CanExpand { get; set; }
        public bool ChildrenLoaded { get; set; }
        public bool IsEditable { get; set; }
        public string ValueText { get; set; } = string.Empty;
        public string RootAnchorKey { get; set; } = string.Empty;
        public string RootModuleName { get; set; } = string.Empty;
        public ulong RootModuleOffset { get; set; }
        public List<UnityChainHop> PathHops { get; set; } = new();

        public PointerChain? BuildPointerChain()
        {
            if (VirtualKind != UnityVirtualNodeKind.None)
                return null;
            if (string.IsNullOrWhiteSpace(RootAnchorKey) && string.IsNullOrWhiteSpace(RootModuleName))
                return null;

            long pendingOffset = (long)RootModuleOffset;
            ulong baseOffset = 0;
            bool baseSet = false;
            var offsets = new List<long>();

            for (int i = 0; i < PathHops.Count; i++)
            {
                UnityChainHop hop = PathHops[i];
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
            string shownLabel = !string.IsNullOrWhiteSpace(DisplayLabel)
                ? DisplayLabel
                : UnityFieldMeta.FormatBackingFieldName(Label);

            if (VirtualKind != UnityVirtualNodeKind.None)
            {
                string extra = string.IsNullOrWhiteSpace(ValueText) ? string.Empty : $"  {ValueText}";
                return $"{shownLabel}{extra}";
            }

            string prefix = IsArrayElement
                ? shownLabel
                : (IsStaticField ? $"[S]+0x{OffsetFromParent:X3}  {shownLabel}" : $"+0x{OffsetFromParent:X3}  {shownLabel}");

            string deadTag = IsDestroyedUnityObject ? " [DESTROYED]" : string.Empty;
            string valStr = string.IsNullOrWhiteSpace(ValueText) ? string.Empty : $"  =  {ValueText}";
            return $"{prefix}   [{TypeLabel}]{deadTag}{valStr}";
        }
    }
}