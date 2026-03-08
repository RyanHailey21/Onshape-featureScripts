FeatureScript 2892;
import(path : "onshape/std/common.fs", version : "2892.0");

/**
 * MF63ZZ Flanged Bearing Press Fit Feature
 * Bearing: ID 3mm, OD 6mm, Flange OD 7.2mm, Width 2.5mm, Flange 0.6mm
 *
 * Select the circular rim edge of each placeholder hole.
 * Creates a stepped pocket: flange recess + deep bore, subtracted in one op.
 */

const BEARING_OD         = 6.0 * millimeter;
const BEARING_FLANGE_OD  = 7.2 * millimeter;
const BEARING_FLANGE_T   = 0.6 * millimeter;
const BEARING_BODY_DEPTH = 1.9 * millimeter;

export const PRESS_FIT_BOUNDS =
{
    (meter)      : [-3e-4, -1e-4, 3e-4],
    (millimeter) : -0.1,
    (inch)       : -0.004
} as LengthBoundSpec;

export const FLANGE_CLEARANCE_BOUNDS =
{
    (meter)      : [0.0, 2e-4, 1e-3],
    (millimeter) : 0.2,
    (inch)       : 0.008
} as LengthBoundSpec;

export const DEPTH_EXTRA_BOUNDS =
{
    (meter)      : [0.0, 2e-4, 2e-3],
    (millimeter) : 0.2,
    (inch)       : 0.008
} as LengthBoundSpec;

annotation { "Feature Type Name" : "MF63ZZ Bearing Press Fit" }
export const mf63zzBearingPressFit = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        annotation {
            "Name"             : "Hole edge(s)",
            "Description"      : "Select the circular rim edge of each placeholder hole.",
            "Filter"           : EntityType.EDGE && GeometryType.CIRCLE,
            "MaxNumberOfPicks" : 20
        }
        definition.holeEdges is Query;

        annotation { "Name" : "Press-fit interference" }
        isLength(definition.pressFitAllowance, PRESS_FIT_BOUNDS);

        annotation { "Name" : "Flange recess clearance" }
        isLength(definition.flangeClearance, FLANGE_CLEARANCE_BOUNDS);

        annotation { "Name" : "Extra depth (bottom clearance)" }
        isLength(definition.extraDepth, DEPTH_EXTRA_BOUNDS);
    }
    {
        const boreDia     = BEARING_OD       + definition.pressFitAllowance;
        const flangeDia   = BEARING_FLANGE_OD + definition.flangeClearance;
        const bodyDepth   = BEARING_BODY_DEPTH + definition.extraDepth;
        const flangeDepth = BEARING_FLANGE_T;

        const edgeArray = evaluateQuery(context, definition.holeEdges);

        for (var i = 0; i < size(edgeArray); i += 1)
        {
            const edge   = edgeArray[i];
            const eid    = id + ("e" ~ toString(i));

            // Get hole center
            const circleDef = evCurveDefinition(context, { "edge" : edge, "returnBSplinesAsOther" : true });
            const center    = circleDef.coordSystem.origin;

            // Get outward normal from adjacent planar face
            const adjFaces = evaluateQuery(context, qAdjacent(edge, AdjacencyType.EDGE, EntityType.FACE));
            var entryFace  = adjFaces[0];
            for (var f in adjFaces)
            {
                if (evSurfaceDefinition(context, { "face" : f }).surfaceType == SurfaceType.PLANE)
                {
                    entryFace = f;
                    break;
                }
            }
            const inward = -evPlane(context, { "face" : entryFace }).normal;

            // Build two cylinders using fCylinder (no sketch needed)
            // bottomCenter = entry face surface, topCenter = depth into part
            fCylinder(context, eid + "cylFlange", {
                "bottomCenter" : center,
                "topCenter"    : center + inward * flangeDepth,
                "radius"       : flangeDia / 2
            });

            fCylinder(context, eid + "cylBore", {
                "bottomCenter" : center,
                "topCenter"    : center + inward * bodyDepth,
                "radius"       : boreDia / 2
            });

            // Subtract both at once from the target body
            opBoolean(context, eid + "cut", {
                "tools" : qUnion([
                    qCreatedBy(eid + "cylFlange", EntityType.BODY),
                    qCreatedBy(eid + "cylBore",   EntityType.BODY)
                ]),
                "targets"       : qOwnerBody(edge),
                "operationType" : BooleanOperationType.SUBTRACTION,
                "keepTools"     : false
            });
        }
    }
);
